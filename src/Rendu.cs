// --render dossier : images de l'overlay (pellicule de l'animation, survol, composition sur un faux écran de jeu)
// et test de la chaîne complète calibrage → scan → bilan. Données de démonstration en mémoire uniquement.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Bulle
{
    static class Rendu
    {
        static List<Entree> Top()
        {
            return Appli.Cat.Entrees.Where(e => e.Valeur > 0 && e.Asset > 0 && !Variantes.EstXL(e.Variante) && File.Exists(Reseau.CheminIcone(e.Asset)))
                .OrderByDescending(e => e.Valeur).ToList();
        }

        static Ligne L(Entree e, int q = 1) { return new Ligne { Nom = e.Nom, Variante = e.Variante, Quantite = q }; }

        // Données de démonstration (mode --dev)
        public static void Demo()
        {
            if (Appli.Cat == null) return;
            var top = Top();
            if (top.Count == 0) top = Appli.Cat.Entrees.Where(e => e.Valeur > 0).OrderByDescending(e => e.Valeur).ToList();
            if (top.Count == 0) return;
            var rnd = new Random(7);
            Func<int, Entree> p = n => top[Math.Min(top.Count - 1, rnd.Next(n))];
            Appli.Inventaire = Enumerable.Range(0, 18).Select(i => L(p(500), rnd.Next(4) == 0 ? 2 : 1)).ToList();
            Appli.CalcDonne = new List<Ligne> { L(p(120)), L(p(300)) };
            Appli.CalcRecoit = new List<Ligne> { L(p(80)), L(p(300)), L(p(500)) };
            Appli.Historique = Enumerable.Range(0, 7).Select(i =>
            {
                var d = new List<Ligne> { L(p(300)) };
                var r = new List<Ligne> { L(p(300)), L(p(600)) };
                if (i % 3 == 1) { var t = d; d = r; r = t; }
                var b = Bilan.Calculer(Appli.Cat, d, r, false);
                return new TradeEnregistre { Date = DateTime.Now.AddHours(-i * 7 - 1), Donne = d, Recoit = r, TotalDonne = b.Donne, TotalRecoit = b.Recoit, Note = i % 2 == 0 ? "overlay" : "calculateur" };
            }).ToList();
        }

        public static void Tout(string dossier)
        {
            Directory.CreateDirectory(dossier);
            Theme.Init();
            Appli.Test = true;
            Appli.Reg = new Reglages();
            Appli.Cat = Stockage.ChargerCatalogue();
            if (Appli.Cat == null) return;
            Appli.Det.Construire(Appli.Cat, null);
            var top = Top();
            var rnd = new Random(11);
            var journal = new System.Text.StringBuilder();

            Rectangle zd, zr;
            List<Entree> verite;
            using (var scene = FauxEcran(top, rnd, out zd, out zr, out verite))
            {
                // calibrage simulé (grille devinée + aperçu)
                var ecranFictif = new Rectangle(-32000, -32000, scene.Width, scene.Height);
                var zdE = zd; zdE.Offset(ecranFictif.Location);
                var zrE = zr; zrE.Offset(ecranFictif.Location);
                using (var cal = new Calibrage(new[] { "Tracez un rectangle autour de VOS cases (ce que vous donnez)", "Tracez un rectangle autour des cases de L'AUTRE joueur (ce que vous recevez)" },
                    new Zone[2], scene, ecranFictif))
                {
                    cal.Show();
                    cal.Simuler(zdE); cal.EtapeSuivante(); cal.Simuler(zrE);
                    Application.DoEvents();
                    using (var b = new Bitmap(scene.Width, scene.Height))
                    {
                        cal.DrawToBitmap(b, new Rectangle(0, 0, scene.Width, scene.Height));
                        b.Save(Path.Combine(dossier, "calibrage.png"));
                    }
                    journal.AppendLine("Grilles devinées : " + cal.Zones[0].Colonnes + "×" + cal.Zones[0].Lignes + " et " + cal.Zones[1].Colonnes + "×" + cal.Zones[1].Lignes + " (attendu 4×2)");
                    cal.Close();
                }

                var px = Pixels.De(scene);
                var zoneD = new Zone { Rect = zd, Colonnes = 4, Lignes = 2 };
                var zoneR = new Zone { Rect = zr, Colonnes = 4, Lignes = 2 };
                Appli.Det.ViderCache();
                var t0 = DateTime.Now;
                var etat = new EtatTrade { Donne = Appli.AnalyserZone(zoneD, px.Sous(zd)), Recoit = Appli.AnalyserZone(zoneR, px.Sous(zr)) };
                etat.DureeMs = (DateTime.Now - t0).TotalMilliseconds;
                int i = 0, justes = 0, pleines = 0;
                foreach (var r in etat.Toutes)
                {
                    var v = verite[i++];
                    if (v == null) continue;
                    pleines++;
                    if (!r.Vide && r.Nom == v.Nom && r.Variante == v.Variante) justes++;
                }
                journal.AppendLine("Scan des 16 cases : " + Math.Round(etat.DureeMs) + " ms, pets reconnus " + justes + "/" + pleines);
                Appli.Reg.ZoneDonne = zoneD; Appli.Reg.ZoneRecoit = zoneR;

                // bandeau : attente, puis pellicule d'ouverture, puis survol
                var bd = new Bandeau();
                bd.PreparerRendu(true);
                bd.Rafraichir();
                using (var im = bd.Image(1.2f)) im.Save(Path.Combine(dossier, "bandeau-attente.png"));
                bd.Afficher(etat);
                var temps = new[] { 0.04f, 0.06f, 0.08f, 0.12f, 0.2f, 0.5f };
                var images = new List<Bitmap>();
                foreach (var t in temps) images.Add(bd.Image(t));
                int lw = images.Max(x => x.Width), lh = images.Sum(x => x.Height);
                using (var film = new Bitmap(lw, lh))
                {
                    using (var g = Graphics.FromImage(film))
                    {
                        g.Clear(Color.FromArgb(60, 90, 130));
                        int y = 0;
                        foreach (var im in images) { g.DrawImage(im, (lw - im.Width) / 2, y); y += im.Height; im.Dispose(); }
                    }
                    film.Save(Path.Combine(dossier, "bandeau-animation.png"));
                }
                bd.Finir(false);
                using (var im = bd.Image(0.01f)) im.Save(Path.Combine(dossier, "bandeau-trade.png"));
                bd.Finir(true);
                using (var im = bd.Image(0.01f)) im.Save(Path.Combine(dossier, "bandeau-survol.png"));
                // alerte anti-arnaque
                bd.Finir(false);
                bd.Flash("Attention : l'autre joueur a retiré Mythic Avernus Tophat", true);
                using (var im = bd.Image(0.4f)) im.Save(Path.Combine(dossier, "bandeau-alerte.png"));
                // mini-menu de démarrage
                Compte.Charger();
                Appli.Inventaire = Enumerable.Range(0, 6).Select(k => L(top[k * 7])).ToList();
                var menu = new MenuDemarrer();
                menu.Ouverture = 1;
                using (var im = menu.Rendre(1f)) im.Save(Path.Combine(dossier, "menu-demarrer.png"));
                // pellicule de l'ouverture « gelée »
                var etapes = new[] { 0.15f, 0.35f, 0.55f, 0.75f, 1f };
                using (var film = new Bitmap(etapes.Length * 430, 540))
                {
                    using (var g = Graphics.FromImage(film))
                    {
                        g.Clear(Color.FromArgb(60, 90, 130));
                        for (int ie = 0; ie < etapes.Length; ie++)
                        {
                            menu.Ouverture = etapes[ie];
                            float k = 1 - (float)Math.Pow(1 - etapes[ie], 3);
                            using (var im = menu.Rendre(k)) g.DrawImage(im, ie * 430, 0);
                        }
                    }
                    film.Save(Path.Combine(dossier, "menu-ouverture.png"));
                }

                // composition « en jeu »
                bd.Finir(false);
                var mq = new Marqueurs();
                var u = Rectangle.Union(zd, zr); u.Inflate(Theme.D(6), Theme.D(6));
                mq.Origine = u.Location;
                mq.Preparer(etat, u);
                using (var compo = new Bitmap(scene))
                using (var g = Graphics.FromImage(compo))
                {
                    using (var m = mq.Rendre()) g.DrawImage(m, u.Location);
                    using (var im = bd.Image(0.01f)) g.DrawImage(im, compo.Width / 2 - im.Width / 2, Theme.D(10) - 22);
                    compo.Save(Path.Combine(dossier, "en-jeu.png"));
                }
                bd.Finir(true);
                using (var compo = new Bitmap(scene))
                using (var g = Graphics.FromImage(compo))
                {
                    using (var m = mq.Rendre()) g.DrawImage(m, u.Location);
                    using (var im = bd.Image(0.01f)) g.DrawImage(im, compo.Width / 2 - im.Width / 2, Theme.D(10) - 22);
                    compo.Save(Path.Combine(dossier, "en-jeu-survol.png"));
                }
            }
            File.WriteAllText(Path.Combine(dossier, "rendu.log"), journal.ToString());
        }

        // Faux écran de jeu : fond, deux panneaux de trade 4×2 avec de vraies icônes.
        static Bitmap FauxEcran(List<Entree> top, Random rnd, out Rectangle zd, out Rectangle zr, out List<Entree> verite)
        {
            var b = new Bitmap(1600, 900);
            verite = new List<Entree>();
            int taille = 84, ecart = 12;
            int zw = 4 * (taille + ecart), zh = 2 * (taille + ecart);
            zd = new Rectangle(250, 330, zw, zh);
            zr = new Rectangle(1600 - 250 - zw, 330, zw, zh);
            using (var g = Graphics.FromImage(b))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.Clear(Color.FromArgb(110, 170, 230));
                using (var br = new SolidBrush(Color.FromArgb(84, 180, 100))) g.FillRectangle(br, 0, 600, 1600, 300);
                var panneau = Rectangle.FromLTRB(zd.Left - 40, zd.Top - 90, zr.Right + 40, zd.Bottom + 110);
                using (var br = new SolidBrush(Color.FromArgb(44, 48, 78))) using (var p = Theme.Arrondi(panneau, 18)) g.FillPath(br, p);
                using (var f = new Font("Segoe UI", 22, FontStyle.Bold)) g.DrawString("Trading", f, Brushes.White, panneau.X + 24, panneau.Y + 14);
                using (var f = new Font("Segoe UI", 13, FontStyle.Bold))
                {
                    g.DrawString("Vous", f, Brushes.White, zd.X, zd.Y - 32);
                    g.DrawString("Joueur", f, Brushes.White, zr.X, zr.Y - 32);
                }
                foreach (var z in new[] { zd, zr })
                    for (int l = 0; l < 2; l++)
                        for (int c = 0; c < 4; c++)
                        {
                            var rc = new Rectangle(z.X + c * (taille + ecart) + ecart / 2, z.Y + l * (taille + ecart) + ecart / 2, taille, taille);
                            bool vide = (z == zd && l == 1 && c >= 2) || (z == zr && l == 1 && c == 3);
                            var e = vide ? null : top[rnd.Next(Math.Min(top.Count, 500))];
                            verite.Add(e);
                            var fc = e != null && e.Variante.Contains("shiny") ? Color.FromArgb(235, 190, 70) : Color.FromArgb(200, 205, 225);
                            using (var br = new SolidBrush(fc)) using (var p = Theme.Arrondi(rc, 10)) g.FillPath(br, p);
                            if (e == null) continue;
                            using (var ic = Detecteur.ChargerBitmap(Reseau.CheminIcone(e.Asset)))
                                g.DrawImage(ic, new Rectangle(rc.X + 7, rc.Y + 7, taille - 14, taille - 14));
                        }
            }
            return b;
        }
    }
}
