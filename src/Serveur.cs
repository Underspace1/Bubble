// Petit serveur HTTP local : sert la web app (dossier web\) et l'API, plus un flux d'événements (SSE)
// pour le temps réel. N'écoute que sur localhost ; l'API exige le jeton tiré au hasard à chaque lancement.
using System;
using System.Collections.Generic;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace Bulle
{
    class Serveur
    {
        HttpListener ecoute;
        public int Port;
        public string Jeton;
        string dossierWeb;
        readonly List<HttpListenerResponse> flux = new List<HttpListenerResponse>();
        readonly object verrouFlux = new object();
        public DateTime DerniereActivite = DateTime.Now;
        string catalogueJson;
        Catalogue catalogueEncode;

        public int NbClients { get { lock (verrouFlux) return flux.Count; } }
        public string Url { get { return "http://localhost:" + Port + "/?jeton=" + Jeton; } }

        public void Demarrer(string web)
        {
            dossierWeb = web;
            var b = new byte[16];
            using (var r = RandomNumberGenerator.Create()) r.GetBytes(b);
            Jeton = BitConverter.ToString(b).Replace("-", "").ToLowerInvariant();
            for (int p = 47821; p < 47841; p++)
            {
                try
                {
                    ecoute = new HttpListener();
                    ecoute.Prefixes.Add("http://localhost:" + p + "/");
                    ecoute.Start();
                    Port = p;
                    break;
                }
                catch { ecoute = null; }
            }
            if (ecoute == null) throw new Exception("Aucun port local libre (47821-47840).");
            new Thread(Boucle) { IsBackground = true, Name = "http" }.Start();
            new Thread(Battement) { IsBackground = true, Name = "sse" }.Start();
        }

        void Boucle()
        {
            while (true)
            {
                HttpListenerContext c;
                try { c = ecoute.GetContext(); } catch { return; }
                ThreadPool.QueueUserWorkItem(_ => { try { Traiter(c); } catch (Exception ex) { try { Erreur(c, 500, ex.Message); } catch { } } });
            }
        }

        // garde les connexions SSE en vie et détecte celles qui sont fermées
        void Battement()
        {
            while (true)
            {
                Thread.Sleep(10000);
                Envoyer(": ping\n\n");
            }
        }

        public void Diffuser(string type, object donnees)
        {
            Envoyer("event: " + type + "\ndata: " + Json.Compact(donnees) + "\n\n");
        }

        void Envoyer(string texte)
        {
            var o = Encoding.UTF8.GetBytes(texte);
            List<HttpListenerResponse> l;
            lock (verrouFlux) l = flux.ToList();
            foreach (var r in l)
            {
                try { lock (r) { r.OutputStream.Write(o, 0, o.Length); r.OutputStream.Flush(); } }
                catch
                {
                    lock (verrouFlux) flux.Remove(r);
                    DerniereActivite = DateTime.Now;
                    try { r.Abort(); } catch { }
                }
            }
        }

        bool Autorise(HttpListenerRequest q)
        {
            // protège contre les pages web qui viseraient localhost (jeton + hôte exact)
            string hote = q.Headers["Host"] ?? "";
            if (hote != "localhost:" + Port && hote != "127.0.0.1:" + Port) return false;
            string j = q.Headers["X-Jeton"] ?? q.QueryString["jeton"];
            return j == Jeton;
        }

        void Traiter(HttpListenerContext c)
        {
            var q = c.Request;
            string chemin = Uri.UnescapeDataString(q.Url.AbsolutePath);
            if (chemin.StartsWith("/icones/")) { Icone(c, chemin.Substring(8)); return; }
            if (chemin == "/avatar.png")
            {
                if (File.Exists(Compte.Avatar)) { c.Response.Headers["Cache-Control"] = "no-cache"; Octets(c, File.ReadAllBytes(Compte.Avatar), "image/png"); }
                else Erreur(c, 404, "");
                return;
            }
            if (!chemin.StartsWith("/api/")) { Fichier(c, chemin); return; }
            if (!Autorise(q)) { Erreur(c, 403, "jeton invalide"); return; }
            string corps = null;
            if (q.HasEntityBody) using (var sr = new StreamReader(q.InputStream, Encoding.UTF8)) corps = sr.ReadToEnd();
            object entree = string.IsNullOrEmpty(corps) ? null : Json.Parse(corps);
            string m = q.HttpMethod;

            if (chemin == "/api/flux") { Flux(c); return; }
            if (chemin == "/api/catalogue") { Texte(c, CatalogueJson(), "application/json"); return; }
            if (chemin == "/api/etat") { Repondre(c, Appli.SurUISync(() => Api.Etat())); return; }
            if (chemin.StartsWith("/api/case/")) { ImageCase(c, chemin.Substring(10).Replace(".png", "")); return; }
            // appels qui passent par Internet : traités ici, hors du fil de l'interface
            if (chemin == "/api/compte") { Repondre(c, Compte.Resume(true)); return; }
            if (chemin == "/api/compte/lier" || chemin == "/api/compte/actualiser")
            {
                try
                {
                    if (chemin.EndsWith("lier")) Compte.Lier(Json.S(Json.G(Json.O(entree), "pseudo")));
                    else Compte.Actualiser();
                    Appli.SurUI(() => { Appli.SignalerDonnees(); Appli.MajMenu(); });
                    Repondre(c, Compte.Resume(false));
                }
                catch (Exception ex) { Erreur(c, 400, ex.Message); }
                return;
            }
            if (chemin == "/api/marche")
            {
                try { Repondre(c, Compte.Marche(q.QueryString["periode"], q.QueryString["sens"])); }
                catch (Exception ex) { Erreur(c, 502, "bgsi.io injoignable : " + ex.Message); }
                return;
            }
            if (m == "POST" || m == "PUT" || m == "PATCH")
            {
                object res = Appli.SurUISync(() => Api.Ecrire(chemin, entree));
                if (res == null) { Erreur(c, 404, "inconnu"); return; }
                Repondre(c, res);
                return;
            }
            Erreur(c, 404, "inconnu");
        }

        string CatalogueJson()
        {
            var cat = Appli.Cat;
            if (cat == null) return "{\"pets\":[]}";
            lock (this)
            {
                if (catalogueEncode != cat) { catalogueJson = Json.Compact(Api.Catalogue(cat)); catalogueEncode = cat; }
                return catalogueJson;
            }
        }

        void Flux(HttpListenerContext c)
        {
            var r = c.Response;
            r.ContentType = "text/event-stream; charset=utf-8";
            r.Headers["Cache-Control"] = "no-cache";
            r.SendChunked = true;
            var o = Encoding.UTF8.GetBytes("retry: 1500\n\n");
            r.OutputStream.Write(o, 0, o.Length);
            r.OutputStream.Flush();
            lock (verrouFlux) flux.Add(r);
            DerniereActivite = DateTime.Now;
            // la réponse reste ouverte : elle sera écrite par Diffuser
        }

        void Icone(HttpListenerContext c, string nom)
        {
            long id;
            if (!long.TryParse(Path.GetFileNameWithoutExtension(nom), out id)) { Erreur(c, 404, ""); return; }
            string p = Reseau.CheminIcone(id);
            if (!File.Exists(p)) { Erreur(c, 404, ""); return; }
            c.Response.Headers["Cache-Control"] = "max-age=604800";
            Octets(c, File.ReadAllBytes(p), "image/png");
        }

        void ImageCase(HttpListenerContext c, string id)
        {
            var r = Appli.CaseConnue(id);
            if (r == null || r.Image == null) { Erreur(c, 404, ""); return; }
            using (var b = r.Image.VersBitmap())
            using (var ms = new MemoryStream())
            {
                b.Save(ms, ImageFormat.Png);
                Octets(c, ms.ToArray(), "image/png");
            }
        }

        static readonly Dictionary<string, string> Types = new Dictionary<string, string>
        {
            { ".html", "text/html; charset=utf-8" }, { ".css", "text/css; charset=utf-8" }, { ".js", "application/javascript; charset=utf-8" },
            { ".svg", "image/svg+xml" }, { ".png", "image/png" }, { ".woff2", "font/woff2" }, { ".ico", "image/x-icon" }
        };

        void Fichier(HttpListenerContext c, string chemin)
        {
            if (chemin == "/" || chemin == "") chemin = "/index.html";
            string p = Path.GetFullPath(Path.Combine(dossierWeb, chemin.TrimStart('/').Replace('/', '\\')));
            if (!p.StartsWith(Path.GetFullPath(dossierWeb), StringComparison.OrdinalIgnoreCase) || !File.Exists(p)) { Erreur(c, 404, "introuvable"); return; }
            string t;
            if (!Types.TryGetValue(Path.GetExtension(p).ToLowerInvariant(), out t)) t = "application/octet-stream";
            c.Response.Headers["Cache-Control"] = "no-cache";
            Octets(c, File.ReadAllBytes(p), t);
        }

        static void Repondre(HttpListenerContext c, object o) { Texte(c, Json.Compact(o), "application/json"); }

        static void Texte(HttpListenerContext c, string s, string type) { Octets(c, Encoding.UTF8.GetBytes(s), type + (type.Contains("charset") ? "" : "; charset=utf-8")); }

        static void Octets(HttpListenerContext c, byte[] o, string type)
        {
            c.Response.ContentType = type;
            c.Response.ContentLength64 = o.Length;
            c.Response.OutputStream.Write(o, 0, o.Length);
            c.Response.OutputStream.Close();
        }

        static void Erreur(HttpListenerContext c, int code, string msg)
        {
            c.Response.StatusCode = code;
            Texte(c, Json.Compact(new Dictionary<string, object> { { "erreur", msg } }), "application/json");
        }
    }
}
