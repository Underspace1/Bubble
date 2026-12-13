// Synchronisation : la value list vient de bgsi.io (un seul appel), les icônes du CDN Roblox.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;

namespace Bulle
{
    static class Reseau
    {
        const string UrlValues = "https://bgsi.io/api/v1/value-list";
        const string UrlMiniatures = "https://thumbnails.roblox.com/v1/assets?returnPolicy=PlaceHolder&size=150x150&format=Png&isCircular=false&assetIds=";
        const string Agent = "Bulle/1.0 (outil perso, cache local)";

        static Reseau()
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            ServicePointManager.DefaultConnectionLimit = 16;
        }

        public static string PostJson(string url, string corps)
        {
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "POST";
            req.UserAgent = Agent;
            req.ContentType = "application/json";
            req.Accept = "application/json";
            req.Timeout = 20000;
            var o = Encoding.UTF8.GetBytes(corps);
            using (var s = req.GetRequestStream()) s.Write(o, 0, o.Length);
            using (var rep = (HttpWebResponse)req.GetResponse())
            using (var sr = new StreamReader(rep.GetResponseStream(), Encoding.UTF8))
                return sr.ReadToEnd();
        }

        public static string GetTexte(string url)
        {
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = Agent;
            req.Accept = "application/json";
            req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            req.Timeout = 60000;
            req.ReadWriteTimeout = 60000;
            using (var rep = (HttpWebResponse)req.GetResponse())
            using (var sr = new StreamReader(rep.GetResponseStream(), Encoding.UTF8))
                return sr.ReadToEnd();
        }

        public static byte[] GetOctets(string url)
        {
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = Agent;
            req.Timeout = 30000;
            using (var rep = (HttpWebResponse)req.GetResponse())
            using (var s = rep.GetResponseStream())
            using (var ms = new MemoryStream())
            {
                s.CopyTo(ms);
                return ms.ToArray();
            }
        }

        // Télécharge la value list, la vérifie puis la remplace sur le disque.
        public static Catalogue MettreAJourValues()
        {
            string json = GetTexte(UrlValues);
            var c = Catalogue.Charger(json, DateTime.Now); // lève une exception si le format a changé
            if (c.Pets.Count < 100) throw new Exception("Réponse inattendue de bgsi.io (" + c.Pets.Count + " pets).");
            Stockage.Ecrire("values.json", json);
            c.MiseAJour = File.GetLastWriteTime(Stockage.FichierValues);
            return c;
        }

        // Asset IDs à télécharger : variantes non XL (l'XL reprend l'image de base) ayant une value.
        public static List<long> IconesNecessaires(Catalogue c, bool toutes)
        {
            var ids = new HashSet<long>();
            foreach (var e in c.Entrees)
            {
                if (e.Asset <= 0 || Variantes.EstXL(e.Variante)) continue;
                if (!toutes && e.Valeur <= 0) continue;
                ids.Add(e.Asset);
            }
            return ids.Where(id => !File.Exists(CheminIcone(id))).ToList();
        }

        public static string CheminIcone(long asset) { return Path.Combine(Stockage.Icones, asset.ToString(CultureInfo.InvariantCulture) + ".png"); }

        // progression(fait, total) ; renvoie le nombre d'icônes obtenues.
        public static int TelechargerIcones(List<long> ids, Action<int, int> progression, Func<bool> annule)
        {
            int total = ids.Count, fait = 0, ok = 0;
            if (total == 0) return 0;
            var urls = new List<KeyValuePair<long, string>>();
            // 1) résoudre les URL CDN par lots de 100
            for (int i = 0; i < ids.Count; i += 100)
            {
                if (annule()) return ok;
                var lot = ids.Skip(i).Take(100).ToList();
                var enAttente = new List<long>(lot);
                for (int essai = 0; essai < 3 && enAttente.Count > 0; essai++)
                {
                    if (essai > 0) Thread.Sleep(1500);
                    string rep;
                    try { rep = GetTexte(UrlMiniatures + string.Join(",", enAttente)); }
                    catch { Thread.Sleep(2000); continue; }
                    var suivants = new List<long>();
                    foreach (var o in Json.A(Json.G(Json.O(Json.Parse(rep)), "data")))
                    {
                        var d = Json.O(o);
                        long id = (long)Json.N(Json.G(d, "targetId"), 0);
                        string etat = Json.S(Json.G(d, "state"));
                        string url = Json.S(Json.G(d, "imageUrl"));
                        if (etat == "Completed" && !string.IsNullOrEmpty(url)) urls.Add(new KeyValuePair<long, string>(id, url));
                        else if (etat == "Pending") suivants.Add(id);
                    }
                    enAttente = suivants;
                }
                progression(Math.Min(total, i + 100) / 4, total);
            }
            // 2) télécharger les PNG (6 en parallèle)
            int index = -1;
            var fils = new List<Thread>();
            for (int t = 0; t < 6; t++)
            {
                var th = new Thread(() =>
                {
                    while (true)
                    {
                        int k = Interlocked.Increment(ref index);
                        if (k >= urls.Count || annule()) return;
                        var kv = urls[k];
                        for (int essai = 0; essai < 3; essai++)
                        {
                            try
                            {
                                var b = GetOctets(kv.Value);
                                string p = CheminIcone(kv.Key);
                                File.WriteAllBytes(p + ".tmp", b);
                                if (File.Exists(p)) File.Delete(p);
                                File.Move(p + ".tmp", p);
                                Interlocked.Increment(ref ok);
                                break;
                            }
                            catch { Thread.Sleep(800); }
                        }
                        int f = Interlocked.Increment(ref fait);
                        progression(total / 4 + (int)((long)f * (total - total / 4) / Math.Max(1, urls.Count)), total);
                    }
                });
                th.IsBackground = true;
                th.Start();
                fils.Add(th);
            }
            foreach (var th in fils) th.Join();
            progression(total, total);
            return ok;
        }
    }
}
