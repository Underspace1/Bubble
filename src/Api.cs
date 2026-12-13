// Contenu de l'API : conversion de l'état en JSON et application des modifications envoyées par la web app.
// Tout est exécuté sur le fil de l'interface (Appli.SurUISync), donc sans conflit avec la boucle de scan.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Bulle
{
    static class Api
    {
        static Dictionary<string, object> O() { return new Dictionary<string, object>(); }

        public static Dictionary<string, object> Catalogue(Catalogue c)
        {
            var pets = new List<object>();
            foreach (var p in c.Pets)
            {
                var d = O();
                d["n"] = p.Nom; d["r"] = p.Rarete; d["l"] = p.Limite ? 1 : 0;
                d["t"] = p.Tags.Cast<object>().ToList();
                var v = O();
                foreach (var x in p.Var.Values)
                    v[x.Cle] = new List<object> { x.Valeur, x.Estimee, x.Demande, Tendance(x.Tendance), x.Asset.ToString() };
                d["v"] = v;
                pets.Add(d);
            }
            var r = O();
            r["maj"] = c.MiseAJour.ToString("o");
            r["raretes"] = c.Raretes.Cast<object>().ToList();
            r["pets"] = pets;
            return r;
        }

        static int Tendance(string t)
        {
            t = (t ?? "").ToLowerInvariant();
            if (t.Contains("up") || t.Contains("ris") || t.Contains("increas")) return 1;
            if (t.Contains("down") || t.Contains("fall") || t.Contains("drop") || t.Contains("decreas")) return -1;
            return 0;
        }

        static List<object> Lignes(IEnumerable<Ligne> l) { return l.Select(x => (object)x.VersJson()).ToList(); }
        static List<Ligne> LireLignes(object o) { return Json.A(o).Select(Ligne.DeJson).Where(l => l != null && l.Nom != null).ToList(); }

        public static Dictionary<string, object> Etat()
        {
            var e = O();
            var r = Appli.Reg;
            e["inventaire"] = Lignes(Appli.Inventaire);
            e["historique"] = Appli.Historique.Select(t => (object)t.VersJson()).ToList();
            var calc = O(); calc["donne"] = Lignes(Appli.CalcDonne); calc["recoit"] = Lignes(Appli.CalcRecoit);
            e["calc"] = calc;
            e["reglages"] = Reglages();
            var det = O();
            det["pret"] = Appli.Det.Pret; det["nombre"] = Appli.Det.Nombre; det["appris"] = Appli.Det.NombreAppris;
            det["preparation"] = Appli.PreparationEnCours;
            e["detection"] = det;
            var ov = O();
            ov["visible"] = Appli.OverlayVisible; ov["pause"] = Appli.EnPause;
            ov["calibre"] = r.ZoneDonne != null && r.ZoneRecoit != null;
            e["overlay"] = ov;
            e["catalogue"] = Appli.Cat == null ? null : Appli.Cat.MiseAJour.ToString("o");
            e["iconesManquantes"] = Appli.Cat == null ? 0 : Reseau.IconesNecessaires(Appli.Cat, false).Count;
            e["synchro"] = Appli.SynchroEnCours;
            e["trade"] = Appli.Dernier == null ? null : Trade(Appli.Dernier);
            e["compte"] = Compte.Resume(false);
            e["favoris"] = Compte.Favoris.Cast<object>().ToList();
            e["courbe"] = Compte.Courbe;
            e["alertes"] = Compte.Alertes.Take(20).ToList();
            return e;
        }

        public static Dictionary<string, object> Reglages()
        {
            var r = Appli.Reg;
            var d = O();
            d["seuil_equitable"] = r.SeuilEquitable;
            d["intervalle_scan"] = r.IntervalleScan;
            d["seuil_confiance"] = r.SeuilConfiance;
            d["marqueurs"] = r.Marqueurs;
            d["ponderation_demande"] = r.PonderationDemande;
            d["zone_donne"] = r.ZoneDonne == null ? null : r.ZoneDonne.VersJson();
            d["zone_recoit"] = r.ZoneRecoit == null ? null : r.ZoneRecoit.VersJson();
            d["zone_inventaire"] = r.ZoneInventaire == null ? null : r.ZoneInventaire.VersJson();
            d["demarrage"] = Demarrage.Actif;
            d["version"] = Program.Version;
            return d;
        }

        public static Dictionary<string, object> Case(ResultatCase c)
        {
            var d = O();
            d["id"] = c.Id;
            d["vide"] = c.Vide;
            d["nom"] = c.Nom;
            d["variante"] = c.Variante;
            d["conf"] = Math.Round(c.Confiance, 3);
            d["douteux"] = c.Douteux(Appli.Reg.SeuilConfiance);
            int q;
            if (!Appli.Quantites.TryGetValue(c.Empreinte, out q)) q = 1;
            d["q"] = q;
            var e = c.Nom == null || Appli.Cat == null ? null : Appli.Cat.Trouver(c.Nom, c.Variante);
            d["valeur"] = e == null ? 0 : e.Valeur;
            d["asset"] = Vignettes.AssetDe(Appli.Cat, c.Nom, c.Variante).ToString();
            d["top"] = c.Top.Take(5).Select(t => (object)new Dictionary<string, object> { { "nom", t.Nom }, { "variante", t.Variante } }).ToList();
            return d;
        }

        public static Dictionary<string, object> Trade(EtatTrade t)
        {
            var d = O();
            d["donne"] = t.Donne.Select(c => (object)Case(c)).ToList();
            d["recoit"] = t.Recoit.Select(c => (object)Case(c)).ToList();
            d["reconnu"] = t.Reconnu;
            d["ms"] = Math.Round(t.DureeMs);
            var b = Appli.BilanDe(t);
            var bd = O();
            bd["donne"] = b.Donne; bd["recoit"] = b.Recoit; bd["ecart"] = b.Ecart; bd["pct"] = b.Pourcent;
            bd["verdict"] = b.Verdict(Appli.Reg.SeuilEquitable);
            bd["inconnus"] = b.Inconnus;
            bd["douteux"] = t.Toutes.Count(c => c.Douteux(Appli.Reg.SeuilConfiance));
            d["bilan"] = bd;
            return d;
        }

        static Dictionary<string, object> Ok() { var d = O(); d["ok"] = true; return d; }

        // Renvoie null si la route est inconnue.
        public static object Ecrire(string chemin, object entree)
        {
            var d = Json.O(entree);
            switch (chemin)
            {
                case "/api/inventaire":
                    Appli.Inventaire = LireLignes(entree);
                    if (!Appli.Test) Stockage.SauverInventaire(Appli.Inventaire);
                    Compte.NoterValue();
                    return Ok();
                case "/api/favoris":
                    Compte.DefinirFavoris(Json.A(entree).Select(Json.S));
                    return Ok();
                case "/api/compte/importer":
                    { var n = Compte.Importer(Json.S(Json.G(d, "mode")) == "remplacer"); var r2 = Ok(); r2["nombre"] = n; Appli.SignalerDonnees(); return r2; }
                case "/api/compte/delier":
                    Compte.Delier(); Appli.SignalerDonnees(); return Ok();
                case "/api/historique":
                    Appli.Historique = Json.A(entree).Select(TradeEnregistre.DeJson).Where(t => t != null).ToList();
                    if (!Appli.Test) Stockage.SauverHistorique(Appli.Historique);
                    return Ok();
                case "/api/historique/ajout":
                    Appli.Enregistrer(LireLignes(Json.G(d, "donne")), LireLignes(Json.G(d, "recoit")), Json.S(Json.G(d, "note")) ?? "calculateur");
                    return Ok();
                case "/api/calc":
                    Appli.CalcDonne = LireLignes(Json.G(d, "donne"));
                    Appli.CalcRecoit = LireLignes(Json.G(d, "recoit"));
                    return Ok();
                case "/api/reglages":
                    var r = Appli.Reg;
                    if (d.ContainsKey("seuil_equitable")) r.SeuilEquitable = Json.N(d["seuil_equitable"], 5);
                    if (d.ContainsKey("intervalle_scan")) r.IntervalleScan = Math.Max(150, (int)Json.N(d["intervalle_scan"], 500));
                    if (d.ContainsKey("seuil_confiance")) r.SeuilConfiance = Json.N(d["seuil_confiance"], 0.6);
                    if (d.ContainsKey("marqueurs")) { r.Marqueurs = Json.B(d["marqueurs"]); if (!r.Marqueurs) Appli.Marq.Effacer(); }
                    if (d.ContainsKey("ponderation_demande")) r.PonderationDemande = Json.B(d["ponderation_demande"]);
                    if (d.ContainsKey("demarrage") && !Appli.Test) Demarrage.Definir(Json.B(d["demarrage"]));
                    if (!Appli.Test) Stockage.SauverReglages(r);
                    Appli.ForcerScan();
                    return Reglages();
                case "/api/corriger":
                    Appli.Corriger(Json.S(Json.G(d, "id")), Json.S(Json.G(d, "nom")), Json.S(Json.G(d, "variante")),
                        (int)Json.N(Json.G(d, "q"), 1), Json.B(Json.G(d, "vide")));
                    return Ok();
            }
            if (chemin.StartsWith("/api/action/"))
            {
                Appli.Action(chemin.Substring(12), d);
                return Ok();
            }
            return null;
        }
    }
}
