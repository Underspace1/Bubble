// Données : catalogue des values, lignes d'inventaire / de trade, réglages, stockage local.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Bulle
{
    static class Variantes
    {
        public static readonly string[] Cles = { "normal", "shiny", "mythic", "shinymythic", "xl", "shinyxl", "mythicxl", "shinymythicxl" };
        public static readonly string[] Bases = { "normal", "shiny", "mythic", "shinymythic" };

        public static string Nom(string k)
        {
            switch (k)
            {
                case "normal": return "Normal";
                case "shiny": return "Shiny";
                case "mythic": return "Mythic";
                case "shinymythic": return "Shiny Mythic";
                case "xl": return "XL";
                case "shinyxl": return "Shiny XL";
                case "mythicxl": return "Mythic XL";
                case "shinymythicxl": return "Shiny Mythic XL";
            }
            return k;
        }

        public static bool EstXL(string k) { return k != null && k.EndsWith("xl"); }

        public static string Base(string k)
        {
            if (!EstXL(k)) return k;
            string b = k.Substring(0, k.Length - 2);
            return b.Length == 0 ? "normal" : b;
        }

        public static string AvecXL(string k, bool xl)
        {
            string b = Base(k);
            if (!xl) return b;
            return b == "normal" ? "xl" : b + "xl";
        }

        public static int Ordre(string k) { return Array.IndexOf(Cles, k); }
    }

    class VarInfo
    {
        public string Cle;
        public double Valeur;
        public double Estimee;
        public double Demande;
        public string Tendance = "stable";
        public string Image;
        public long Asset;
    }

    class Pet
    {
        public string Nom;
        public string Rarete;
        public bool Limite;
        public string[] Tags = new string[0];
        public readonly Dictionary<string, VarInfo> Var = new Dictionary<string, VarInfo>();
    }

    // Un pet dans une variante donnée : l'unité qu'on échange.
    class Entree
    {
        public Pet Pet;
        public VarInfo V;
        public string Nom { get { return Pet.Nom; } }
        public string Variante { get { return V.Cle; } }
        public string Libelle { get { return V.Cle == "normal" ? Pet.Nom : Variantes.Nom(V.Cle) + " " + Pet.Nom; } }
        public bool Estimee { get { return V.Valeur <= 0 && V.Estimee > 0; } }
        public double Valeur { get { return V.Valeur > 0 ? V.Valeur : V.Estimee; } }
        public long Asset { get { return V.Asset; } }
    }

    class Catalogue
    {
        public readonly List<Pet> Pets = new List<Pet>();
        public readonly List<Entree> Entrees = new List<Entree>();
        public readonly Dictionary<string, Pet> ParNom = new Dictionary<string, Pet>(StringComparer.OrdinalIgnoreCase);
        public DateTime MiseAJour;
        public string[] Raretes = new string[0];

        static readonly Regex ReAsset = new Regex(@"/assets/(\d+)", RegexOptions.Compiled);

        public static Catalogue Charger(string json, DateTime quand)
        {
            var c = new Catalogue();
            c.MiseAJour = quand;
            var racine = Json.O(Json.Parse(json));
            foreach (var po in Json.A(Json.G(racine, "pets")))
            {
                var d = Json.O(po);
                if (d == null) continue;
                var p = new Pet();
                p.Nom = Json.S(Json.G(d, "name")) ?? "?";
                p.Rarete = Json.S(Json.G(d, "rarity")) ?? "";
                p.Limite = Json.B(Json.G(d, "limited"));
                p.Tags = Json.A(Json.G(d, "tags")).Select(t => Json.S(t)).Where(t => t != null).ToArray();
                var vals = Json.O(Json.G(d, "values"));
                var est = Json.O(Json.G(d, "estimated_values"));
                var dem = Json.O(Json.G(d, "demands"));
                var tre = Json.O(Json.G(d, "trends"));
                var img = Json.O(Json.G(d, "variants"));
                if (vals == null) continue;
                foreach (var k in Variantes.Cles)
                {
                    if (!vals.ContainsKey(k)) continue;
                    var v = new VarInfo();
                    v.Cle = k;
                    v.Valeur = Json.N(Json.G(vals, k), 0);
                    v.Estimee = Json.N(Json.G(est, k), 0);
                    v.Demande = Json.N(Json.G(dem, k), 0);
                    v.Tendance = Json.S(Json.G(tre, k)) ?? "stable";
                    v.Image = Json.S(Json.G(img, k)) ?? Json.S(Json.G(d, "image"));
                    if (v.Image != null)
                    {
                        var m = ReAsset.Match(v.Image);
                        if (m.Success) long.TryParse(m.Groups[1].Value, out v.Asset);
                    }
                    p.Var[k] = v;
                }
                if (p.Var.Count == 0) continue;
                c.Pets.Add(p);
                if (!c.ParNom.ContainsKey(p.Nom)) c.ParNom[p.Nom] = p;
                foreach (var v in p.Var.Values.OrderBy(x => Variantes.Ordre(x.Cle)))
                    c.Entrees.Add(new Entree { Pet = p, V = v });
            }
            c.Raretes = c.Pets.Select(p => p.Rarete).Where(r => r.Length > 0).Distinct().OrderBy(r => r).ToArray();
            return c;
        }

        public Entree Trouver(string nom, string variante)
        {
            Pet p;
            if (nom == null || !ParNom.TryGetValue(nom, out p)) return null;
            VarInfo v;
            if (!p.Var.TryGetValue(variante ?? "normal", out v)) return null;
            return new Entree { Pet = p, V = v };
        }

        // Valeur d'un pet en variante XL quand le site ne la donne pas : on garde la base.
        public double ValeurDe(string nom, string variante)
        {
            var e = Trouver(nom, variante);
            if (e != null && e.Valeur > 0) return e.Valeur;
            return 0;
        }
    }

    // Une ligne d'inventaire ou de trade.
    class Ligne
    {
        public string Nom;
        public string Variante = "normal";
        public int Quantite = 1;
        public double Confiance = 1;   // < 1 si issue de la détection

        public Ligne Copie() { return (Ligne)MemberwiseClone(); }

        public Dictionary<string, object> VersJson()
        {
            var d = new Dictionary<string, object>();
            d["nom"] = Nom; d["variante"] = Variante; d["quantite"] = Quantite;
            return d;
        }

        public static Ligne DeJson(object o)
        {
            var d = Json.O(o);
            if (d == null) return null;
            return new Ligne
            {
                Nom = Json.S(Json.G(d, "nom")),
                Variante = Json.S(Json.G(d, "variante")) ?? "normal",
                Quantite = (int)Json.N(Json.G(d, "quantite"), 1)
            };
        }
    }

    class TradeEnregistre
    {
        public DateTime Date;
        public List<Ligne> Donne = new List<Ligne>();
        public List<Ligne> Recoit = new List<Ligne>();
        public double TotalDonne, TotalRecoit;
        public string Note = "";

        public Dictionary<string, object> VersJson()
        {
            var d = new Dictionary<string, object>();
            d["date"] = Date.ToString("o", CultureInfo.InvariantCulture);
            d["donne"] = Donne.Select(l => (object)l.VersJson()).ToList();
            d["recoit"] = Recoit.Select(l => (object)l.VersJson()).ToList();
            d["total_donne"] = TotalDonne;
            d["total_recoit"] = TotalRecoit;
            d["note"] = Note;
            return d;
        }

        public static TradeEnregistre DeJson(object o)
        {
            var d = Json.O(o);
            if (d == null) return null;
            var t = new TradeEnregistre();
            DateTime.TryParse(Json.S(Json.G(d, "date")), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out t.Date);
            t.Donne = Json.A(Json.G(d, "donne")).Select(Ligne.DeJson).Where(l => l != null).ToList();
            t.Recoit = Json.A(Json.G(d, "recoit")).Select(Ligne.DeJson).Where(l => l != null).ToList();
            t.TotalDonne = Json.N(Json.G(d, "total_donne"), 0);
            t.TotalRecoit = Json.N(Json.G(d, "total_recoit"), 0);
            t.Note = Json.S(Json.G(d, "note")) ?? "";
            return t;
        }
    }

    // Une zone d'écran découpée en grille de cases.
    class Zone
    {
        public Rectangle Rect;
        public int Colonnes = 4, Lignes = 2;
        public bool Valide { get { return Rect.Width > 8 && Rect.Height > 8 && Colonnes > 0 && Lignes > 0; } }

        public Rectangle Case(int c, int l)
        {
            double w = Rect.Width / (double)Colonnes, h = Rect.Height / (double)Lignes;
            int x0 = (int)Math.Round(Rect.X + c * w), y0 = (int)Math.Round(Rect.Y + l * h);
            int x1 = (int)Math.Round(Rect.X + (c + 1) * w), y1 = (int)Math.Round(Rect.Y + (l + 1) * h);
            return new Rectangle(x0, y0, x1 - x0, y1 - y0);
        }

        public Dictionary<string, object> VersJson()
        {
            var d = new Dictionary<string, object>();
            d["x"] = Rect.X; d["y"] = Rect.Y; d["w"] = Rect.Width; d["h"] = Rect.Height;
            d["colonnes"] = Colonnes; d["lignes"] = Lignes;
            return d;
        }

        public static Zone DeJson(object o)
        {
            var d = Json.O(o);
            if (d == null) return null;
            var z = new Zone();
            z.Rect = new Rectangle((int)Json.N(Json.G(d, "x"), 0), (int)Json.N(Json.G(d, "y"), 0),
                (int)Json.N(Json.G(d, "w"), 0), (int)Json.N(Json.G(d, "h"), 0));
            z.Colonnes = Math.Max(1, (int)Json.N(Json.G(d, "colonnes"), 4));
            z.Lignes = Math.Max(1, (int)Json.N(Json.G(d, "lignes"), 2));
            return z;
        }
    }

    class Reglages
    {
        public double SeuilEquitable = 5;      // % d'écart considéré comme équitable
        public int IntervalleScan = 500;        // ms
        public double SeuilConfiance = 0.6;     // en dessous : case marquée « à vérifier » (réglé par l'autotest)
        public bool Marqueurs = true;           // étiquettes posées sur les cases en jeu
        public bool PonderationDemande = false; // ajuste les totaux selon la demande
        public Zone ZoneDonne, ZoneRecoit, ZoneInventaire;
        public Point OverlayPos = new Point(0, 0); // décalage du bandeau par rapport au haut-centre de l'écran
        public bool OverlayCompact;

        public Dictionary<string, object> VersJson()
        {
            var d = new Dictionary<string, object>();
            d["seuil_equitable"] = SeuilEquitable;
            d["intervalle_scan"] = IntervalleScan;
            d["seuil_confiance"] = SeuilConfiance;
            d["marqueurs"] = Marqueurs;
            d["ponderation_demande"] = PonderationDemande;
            d["zone_donne"] = ZoneDonne == null ? null : ZoneDonne.VersJson();
            d["zone_recoit"] = ZoneRecoit == null ? null : ZoneRecoit.VersJson();
            d["zone_inventaire"] = ZoneInventaire == null ? null : ZoneInventaire.VersJson();
            d["bandeau_dx"] = OverlayPos.X; d["bandeau_dy"] = OverlayPos.Y;
            d["overlay_compact"] = OverlayCompact;
            return d;
        }

        public static Reglages DeJson(object o)
        {
            var r = new Reglages();
            var d = Json.O(o);
            if (d == null) return r;
            r.SeuilEquitable = Json.N(Json.G(d, "seuil_equitable"), 5);
            r.IntervalleScan = Math.Max(150, (int)Json.N(Json.G(d, "intervalle_scan"), 500));
            r.SeuilConfiance = Json.N(Json.G(d, "seuil_confiance"), 0.6);
            r.Marqueurs = !d.ContainsKey("marqueurs") || Json.B(Json.G(d, "marqueurs"));
            r.PonderationDemande = Json.B(Json.G(d, "ponderation_demande"));
            r.ZoneDonne = Zone.DeJson(Json.G(d, "zone_donne"));
            r.ZoneRecoit = Zone.DeJson(Json.G(d, "zone_recoit"));
            r.ZoneInventaire = Zone.DeJson(Json.G(d, "zone_inventaire"));
            r.OverlayPos = new Point((int)Json.N(Json.G(d, "bandeau_dx"), 0), (int)Json.N(Json.G(d, "bandeau_dy"), 0));
            r.OverlayCompact = Json.B(Json.G(d, "overlay_compact"));
            return r;
        }
    }

    // Tout ce qui est écrit sur le disque vit dans le dossier « data » à côté de l'exe.
    static class Stockage
    {
        public static string Dossier;
        public static string Icones { get { return Path.Combine(Dossier, "icones"); } }
        public static string FichierValues { get { return Path.Combine(Dossier, "values.json"); } }

        public static void Init(string dossier)
        {
            Dossier = dossier;
            Directory.CreateDirectory(Dossier);
            Directory.CreateDirectory(Icones);
        }

        public static string Lire(string nom)
        {
            string p = Path.Combine(Dossier, nom);
            return File.Exists(p) ? File.ReadAllText(p, Encoding.UTF8) : null;
        }

        public static void Ecrire(string nom, string contenu)
        {
            string p = Path.Combine(Dossier, nom);
            string tmp = p + ".tmp";
            File.WriteAllText(tmp, contenu, new UTF8Encoding(false));
            if (File.Exists(p)) File.Replace(tmp, p, null); else File.Move(tmp, p);
        }

        public static Catalogue ChargerCatalogue()
        {
            if (!File.Exists(FichierValues)) return null;
            try { return Catalogue.Charger(File.ReadAllText(FichierValues, Encoding.UTF8), File.GetLastWriteTime(FichierValues)); }
            catch { return null; }
        }

        public static Reglages ChargerReglages()
        {
            try { var s = Lire("reglages.json"); return s == null ? new Reglages() : Reglages.DeJson(Json.Parse(s)); }
            catch { return new Reglages(); }
        }
        public static void SauverReglages(Reglages r) { Ecrire("reglages.json", Json.Write(r.VersJson())); }

        public static List<Ligne> ChargerInventaire()
        {
            try
            {
                var s = Lire("inventaire.json");
                if (s == null) return new List<Ligne>();
                return Json.A(Json.Parse(s)).Select(Ligne.DeJson).Where(l => l != null).ToList();
            }
            catch { return new List<Ligne>(); }
        }
        public static void SauverInventaire(List<Ligne> l) { Ecrire("inventaire.json", Json.Write(l.Select(x => (object)x.VersJson()).ToList())); }

        public static List<TradeEnregistre> ChargerHistorique()
        {
            try
            {
                var s = Lire("historique.json");
                if (s == null) return new List<TradeEnregistre>();
                return Json.A(Json.Parse(s)).Select(TradeEnregistre.DeJson).Where(t => t != null).ToList();
            }
            catch { return new List<TradeEnregistre>(); }
        }
        public static void SauverHistorique(List<TradeEnregistre> l) { Ecrire("historique.json", Json.Write(l.Select(x => (object)x.VersJson()).ToList())); }
    }

    static class Fmt
    {
        static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");

        // 225000 -> « 225K », 1250000 -> « 1,25M »
        public static string Court(double v)
        {
            double a = Math.Abs(v);
            string s;
            if (a >= 1e9) s = (a / 1e9).ToString(a >= 1e11 ? "0" : a >= 1e10 ? "0.#" : "0.##", Fr) + "B";
            else if (a >= 1e6) s = (a / 1e6).ToString(a >= 1e8 ? "0" : a >= 1e7 ? "0.#" : "0.##", Fr) + "M";
            else if (a >= 1e3) s = (a / 1e3).ToString(a >= 1e5 ? "0" : a >= 1e4 ? "0.#" : "0.##", Fr) + "K";
            else s = a.ToString("0", Fr);
            return v < 0 ? "−" + s : s;
        }

        public static string Signe(double v) { return (v > 0 ? "+" : "") + Court(v); }

        public static string Long(double v) { return v.ToString("N0", Fr); }

        public static string Pct(double v) { return (v > 0 ? "+" : v < 0 ? "−" : "") + Math.Abs(v).ToString("0.0", Fr) + " %"; }

        public static string Demande(double d) { return d.ToString("0.#", Fr); }

        public static string Date(DateTime d) { return d.ToString("dd/MM/yyyy HH:mm", Fr); }
    }

    // Calcul d'un trade, partagé entre le calculateur et l'overlay.
    class Bilan
    {
        public double Donne, Recoit, DemandeDonne, DemandeRecoit;
        public int NbDonne, NbRecoit, Inconnus;
        public double Ecart { get { return Recoit - Donne; } }
        public double Pourcent { get { return Donne > 0 ? (Recoit - Donne) / Donne * 100 : (Recoit > 0 ? 100 : 0); } }

        public int Verdict(double seuil) // 1 gagnant, 0 équitable, -1 perdant
        {
            if (Donne <= 0 && Recoit <= 0) return 0;
            if (Pourcent > seuil) return 1;
            if (Pourcent < -seuil) return -1;
            return 0;
        }

        public static string TexteVerdict(int v) { return v > 0 ? "Gagnant" : v < 0 ? "Perdant" : "Équitable"; }

        public static Bilan Calculer(Catalogue c, IEnumerable<Ligne> donne, IEnumerable<Ligne> recoit, bool ponderer)
        {
            var b = new Bilan();
            double dd = 0, dr = 0;
            Somme(c, donne, ponderer, ref b.Donne, ref dd, ref b.NbDonne, ref b.Inconnus);
            Somme(c, recoit, ponderer, ref b.Recoit, ref dr, ref b.NbRecoit, ref b.Inconnus);
            b.DemandeDonne = b.NbDonne > 0 ? dd / b.NbDonne : 0;
            b.DemandeRecoit = b.NbRecoit > 0 ? dr / b.NbRecoit : 0;
            return b;
        }

        static void Somme(Catalogue c, IEnumerable<Ligne> l, bool ponderer, ref double total, ref double dem, ref int nb, ref int inconnus)
        {
            foreach (var x in l)
            {
                var e = c == null ? null : c.Trouver(x.Nom, x.Variante);
                if (e == null || e.Valeur <= 0) { inconnus++; continue; }
                double v = e.Valeur * x.Quantite;
                // Pondération : demande 0..5, neutre à 2,5 ; ±20 % au maximum.
                if (ponderer) v *= 1 + (Math.Min(5, e.V.Demande) - 2.5) * 0.08;
                total += v;
                dem += e.V.Demande * x.Quantite;
                nb += x.Quantite;
            }
        }
    }
}
