// Compte lié (pseudo Roblox, données publiques de bgsi.io), Marché, favoris, courbe de value, alertes.
// Aucun mot de passe : on lit seulement ce que bgsi.io et Roblox affichent publiquement pour un joueur.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Bulle
{
    static class Compte
    {
        const string Bgsi = "https://bgsi.io/api/v1/";
        public static Dictionary<string, object> Donnees; // null si aucun compte lié
        static readonly object verrou = new object();

        public static string Avatar { get { return Path.Combine(Stockage.Dossier, "avatar.png"); } }
        public static bool Lie { get { return Donnees != null; } }
        public static string Nom { get { return Donnees == null ? null : Json.S(Json.G(Donnees, "display_name")) ?? Json.S(Json.G(Donnees, "username")); } }

        public static void Charger()
        {
            try { var s = Stockage.Lire("compte.json"); Donnees = s == null ? null : Json.O(Json.Parse(s)); } catch { Donnees = null; }
            try { var s = Stockage.Lire("favoris.json"); Favoris = s == null ? new List<string>() : Json.A(Json.Parse(s)).Select(Json.S).Where(x => x != null).ToList(); } catch { Favoris = new List<string>(); }
            try { var s = Stockage.Lire("courbe.json"); Courbe = s == null ? new List<object>() : Json.A(Json.Parse(s)); } catch { Courbe = new List<object>(); }
            try { var s = Stockage.Lire("alertes.json"); Alertes = s == null ? new List<object>() : Json.A(Json.Parse(s)); } catch { Alertes = new List<object>(); }
        }

        static void Sauver() { if (!Appli.Test) Stockage.Ecrire("compte.json", Json.Write(Donnees)); }

        // ---------- liaison ----------

        public static Dictionary<string, object> Lier(string pseudo)
        {
            pseudo = (pseudo ?? "").Trim().TrimStart('@');
            if (!Regex.IsMatch(pseudo, @"^[A-Za-z0-9_]{3,20}$")) throw new Exception("Pseudo Roblox invalide (3 à 20 lettres, chiffres ou _).");
            var d = ChercherBgsi(pseudo) ?? ChercherRoblox(pseudo);
            if (d == null) throw new Exception("Aucun joueur Roblox ne s'appelle « " + pseudo + " ».");
            d["lie_le"] = DateTime.Now.ToString("o");
            Completer(d);
            lock (verrou) Donnees = d;
            Sauver();
            return d;
        }

        public static void Actualiser()
        {
            var ancien = Donnees;
            if (ancien == null) return;
            string pseudo = Json.S(Json.G(ancien, "username"));
            var d = ChercherBgsi(pseudo) ?? ChercherRoblox(pseudo);
            if (d == null) return;
            d["lie_le"] = Json.G(ancien, "lie_le");
            Completer(d);
            lock (verrou) Donnees = d;
            Sauver();
        }

        public static void Delier()
        {
            lock (verrou) Donnees = null;
            if (Appli.Test) return;
            try { File.Delete(Path.Combine(Stockage.Dossier, "compte.json")); } catch { }
            try { File.Delete(Avatar); } catch { }
        }

        static Dictionary<string, object> ChercherBgsi(string pseudo)
        {
            try
            {
                var r = Json.O(Json.Parse(Reseau.GetTexte(Bgsi + "players?limit=10&search=" + Uri.EscapeDataString(pseudo))));
                foreach (var o in Json.A(Json.G(r, "items")))
                {
                    var p = Json.O(o);
                    if (!string.Equals(Json.S(Json.G(p, "username")), pseudo, StringComparison.OrdinalIgnoreCase)) continue;
                    var d = new Dictionary<string, object>();
                    foreach (var k in new[] { "user_id", "username", "display_name", "avatar_url", "rank", "inventory_value", "hatches", "bubbles", "last_seen_at", "pet_quantity", "pet_stacks" })
                        d[k] = Json.G(p, k);
                    d["user_id"] = Json.S(Json.G(p, "user_id"));
                    d["sur_bgsi"] = true;
                    d["pet_counts"] = Json.A(Json.G(p, "pet_counts"));
                    // historique de value (instantanés bgsi.io)
                    try
                    {
                        var s = Json.O(Json.Parse(Reseau.GetTexte(Bgsi + "players/" + d["user_id"] + "/snapshots")));
                        d["snapshots"] = Json.A(Json.G(s, "items")).Select(x =>
                        {
                            var y = Json.O(x);
                            return (object)new Dictionary<string, object> { { "t", Json.G(y, "observed_at") }, { "v", Json.G(y, "value") }, { "q", Json.G(y, "pet_quantity") } };
                        }).ToList();
                    }
                    catch { d["snapshots"] = new List<object>(); }
                    return d;
                }
            }
            catch { }
            return null;
        }

        static Dictionary<string, object> ChercherRoblox(string pseudo)
        {
            try
            {
                var r = Json.O(Json.Parse(Reseau.PostJson("https://users.roblox.com/v1/usernames/users",
                    "{\"usernames\":[" + Json.Compact(pseudo) + "],\"excludeBannedUsers\":true}")));
                var u = Json.O(Json.A(Json.G(r, "data")).FirstOrDefault());
                if (u == null) return null;
                var d = new Dictionary<string, object>();
                d["user_id"] = ((long)Json.N(Json.G(u, "id"), 0)).ToString(CultureInfo.InvariantCulture);
                d["username"] = Json.S(Json.G(u, "name"));
                d["display_name"] = Json.S(Json.G(u, "displayName"));
                d["sur_bgsi"] = false;
                d["pet_counts"] = new List<object>();
                d["snapshots"] = new List<object>();
                try
                {
                    var t = Json.O(Json.Parse(Reseau.GetTexte("https://thumbnails.roblox.com/v1/users/avatar-headshot?size=150x150&format=Png&isCircular=false&userIds=" + d["user_id"])));
                    d["avatar_url"] = Json.S(Json.G(Json.O(Json.A(Json.G(t, "data")).FirstOrDefault()), "imageUrl"));
                }
                catch { }
                return d;
            }
            catch { return null; }
        }

        static void Completer(Dictionary<string, object> d)
        {
            d["maj"] = DateTime.Now.ToString("o");
            string url = Json.S(Json.G(d, "avatar_url"));
            if (url != null && !Appli.Test) try { File.WriteAllBytes(Avatar, Reseau.GetOctets(url)); } catch { }
        }

        // Résumé pour l'API (sans la liste complète des pets)
        public static Dictionary<string, object> Resume(bool complet)
        {
            var d = Donnees;
            if (d == null) return null;
            var r = new Dictionary<string, object>();
            foreach (var kv in d) if (kv.Key != "pet_counts" && (complet || kv.Key != "snapshots")) r[kv.Key] = kv.Value;
            r["nb_pets_bgsi"] = Json.A(Json.G(d, "pet_counts")).Count;
            if (complet) r["pets"] = PetsDuCompte().Select(l => (object)l.VersJson()).ToList();
            return r;
        }

        // Pets publics du compte, rattachés aux noms du catalogue
        public static List<Ligne> PetsDuCompte()
        {
            var res = new List<Ligne>();
            var d = Donnees;
            if (d == null) return res;
            foreach (var o in Json.A(Json.G(d, "pet_counts")))
            {
                var p = Json.O(o);
                string nom = Json.S(Json.G(p, "name")), v = (Json.S(Json.G(p, "variant")) ?? "normal").ToLowerInvariant();
                if (nom == null) continue;
                Pet pet;
                if (Appli.Cat != null && Appli.Cat.ParNom.TryGetValue(nom, out pet)) nom = pet.Nom;
                if (Array.IndexOf(Variantes.Cles, v) < 0) v = "normal";
                res.Add(new Ligne { Nom = nom, Variante = v, Quantite = Math.Max(1, (int)Json.N(Json.G(p, "quantity"), 1)) });
            }
            return res;
        }

        public static int Importer(bool remplacer)
        {
            var pets = PetsDuCompte();
            if (remplacer) Appli.Inventaire = pets;
            else
                foreach (var l in pets)
                {
                    var x = Appli.Inventaire.FirstOrDefault(y => y.Nom == l.Nom && y.Variante == l.Variante);
                    if (x == null) Appli.Inventaire.Add(l); else x.Quantite = Math.Max(x.Quantite, l.Quantite);
                }
            if (!Appli.Test) Stockage.SauverInventaire(Appli.Inventaire);
            NoterValue();
            return pets.Count;
        }

        // ---------- Marché (hausses / baisses publiées par bgsi.io) ----------

        static readonly Dictionary<string, KeyValuePair<DateTime, List<object>>> marche = new Dictionary<string, KeyValuePair<DateTime, List<object>>>();

        public static List<object> Marche(string periode, string sens)
        {
            if (!new[] { "24h", "7d", "30d" }.Contains(periode)) periode = "7d";
            if (sens != "drop") sens = "rise";
            string cle = periode + sens;
            lock (marche)
            {
                KeyValuePair<DateTime, List<object>> c;
                if (marche.TryGetValue(cle, out c) && (DateTime.Now - c.Key).TotalMinutes < 15) return c.Value;
            }
            var r = Json.O(Json.Parse(Reseau.GetTexte(Bgsi + "value-changes?field=value&limit=40&period=" + periode + "&sort=" + sens)));
            // les corrections de coquilles (ex. « 4.75 » → « 4,750,000 » = +99 999 900 %) ne sont pas de vrais mouvements
            Func<object, double> nombre = o => { double v; return double.TryParse((Json.S(o) ?? "").Replace(",", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : -1; };
            var l = Json.A(Json.G(r, "items")).Where(o =>
            {
                var x = Json.O(o);
                if (Math.Abs(Json.N(Json.G(x, "change_pct"), 0)) >= 5000) return false;
                double a = nombre(Json.G(x, "old")), b = nombre(Json.G(x, "new"));
                return !(a >= 0 && b >= 0 && Math.Min(a, b) < 100 && Math.Max(a, b) > 10000);
            }).Select(o =>
            {
                var x = Json.O(o);
                var m = Regex.Match(Json.S(Json.G(x, "image_url")) ?? "", @"/assets/(\d+)");
                var mv = Regex.Match(Json.S(Json.G(x, "pet_url")) ?? "", @"variant=(\w+)|/pet/[^/?]+/(\w+)");
                return (object)new Dictionary<string, object>
                {
                    { "label", Json.G(x, "label") }, { "old", Json.G(x, "old") }, { "new", Json.G(x, "new") },
                    { "pct", Json.G(x, "change_pct") }, { "asset", m.Success ? m.Groups[1].Value : "" },
                    { "variante", mv.Success ? (mv.Groups[1].Success ? mv.Groups[1].Value : mv.Groups[2].Value) : "normal" },
                    { "quand", Json.G(x, "posted_at") }, { "up", Json.G(x, "up") }, { "down", Json.G(x, "down") }, { "url", Json.G(x, "pet_url") }
                };
            }).ToList();
            lock (marche) marche[cle] = new KeyValuePair<DateTime, List<object>>(DateTime.Now, l);
            return l;
        }

        // ---------- favoris ----------

        public static List<string> Favoris = new List<string>();

        public static void DefinirFavoris(IEnumerable<string> l)
        {
            Favoris = l.Where(x => x != null).Distinct().ToList();
            if (!Appli.Test) Stockage.Ecrire("favoris.json", Json.Write(Favoris.Cast<object>().ToList()));
        }

        // ---------- courbe de la value de l'inventaire ----------

        public static List<object> Courbe = new List<object>();

        public static void NoterValue()
        {
            if (Appli.Cat == null) return;
            double v = Appli.Inventaire.Sum(l => { var e = Appli.Cat.Trouver(l.Nom, l.Variante); return e == null ? 0 : e.Valeur * l.Quantite; });
            long t = (long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds;
            var dernier = Json.O(Courbe.LastOrDefault());
            // un point par tranche de 30 min au plus : le dernier est remplacé s'il est trop récent
            if (dernier != null && t - (long)Json.N(Json.G(dernier, "t"), 0) < 1800) Courbe.RemoveAt(Courbe.Count - 1);
            Courbe.Add(new Dictionary<string, object> { { "t", t }, { "v", v } });
            if (Courbe.Count > 2000) Courbe.RemoveRange(0, Courbe.Count - 2000);
            if (!Appli.Test) Stockage.Ecrire("courbe.json", Json.Write(Courbe));
        }

        // ---------- alertes de variation ----------

        public static List<object> Alertes = new List<object>();

        // Compare deux catalogues pour les favoris et l'inventaire ; renvoie les variations (les plus fortes d'abord).
        public static List<Dictionary<string, object>> Variations(Catalogue avant, Catalogue apres)
        {
            var res = new List<Dictionary<string, object>>();
            if (avant == null || apres == null) return res;
            var suivis = new HashSet<string>(Favoris);
            foreach (var l in Appli.Inventaire) suivis.Add(l.Nom + "|" + l.Variante);
            foreach (var s in suivis)
            {
                var p = s.Split('|');
                if (p.Length < 2) continue;
                var a = avant.Trouver(p[0], p[1]); var b = apres.Trouver(p[0], p[1]);
                if (a == null || b == null || a.Valeur <= 0 || b.Valeur <= 0 || Math.Abs(a.Valeur - b.Valeur) < 0.5) continue;
                res.Add(new Dictionary<string, object>
                {
                    { "nom", p[0] }, { "variante", p[1] }, { "avant", a.Valeur }, { "apres", b.Valeur },
                    { "pct", (b.Valeur - a.Valeur) / a.Valeur * 100 }, { "favori", Favoris.Contains(s) },
                    { "quand", DateTime.Now.ToString("o") }
                });
            }
            res = res.OrderByDescending(x => Math.Abs((double)x["pct"])).ToList();
            if (res.Count > 0)
            {
                Alertes.InsertRange(0, res.Cast<object>());
                if (Alertes.Count > 60) Alertes.RemoveRange(60, Alertes.Count - 60);
                if (!Appli.Test) Stockage.Ecrire("alertes.json", Json.Write(Alertes));
            }
            return res;
        }
    }
}
