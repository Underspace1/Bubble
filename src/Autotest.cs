// Autotest de la détection sur des écrans de trade synthétiques (sans toucher au jeu ni au bureau).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Text;

namespace Bulle
{
    static class Autotest
    {
        public static void Lancer(string journal, int scenes)
        {
            var log = new StringBuilder();
            Action<string> L = s => { log.AppendLine(s); File.WriteAllText(journal, log.ToString()); };
            var cat = Stockage.ChargerCatalogue();
            if (cat == null) { L("Pas de values.json : lancer --sync d'abord."); return; }
            var det = new Detecteur();
            var sw = Stopwatch.StartNew();
            det.Construire(cat, null);
            L(string.Format("Gabarits : {0} construits en {1} ms", det.Nombre, sw.ElapsedMilliseconds));

            var dispo = cat.Entrees.Where(e => e.Asset > 0 && !Variantes.EstXL(e.Variante) && e.Valeur > 0
                                              && File.Exists(Reseau.CheminIcone(e.Asset))).ToList();
            // un asset partagé par plusieurs entrées : la vérité attendue est la première cible du gabarit
            var premiere = new Dictionary<long, Entree>();
            foreach (var e in cat.Entrees.OrderByDescending(x => x.Valeur))
                if (e.Asset > 0 && !Variantes.EstXL(e.Variante) && !premiere.ContainsKey(e.Asset)) premiere[e.Asset] = e;
            L("Icônes disponibles : " + dispo.Count);
            if (dispo.Count == 0) return;

            var rnd = new Random(1234);
            int cases = 0, justes = 0, vides = 0, videsJustes = 0, grillesJustes = 0, surs = 0, sursFaux = 0, douteuxJustes = 0, douteux = 0;
            double tempsTotal = 0;
            var erreurs = new List<string>();
            var confs = new List<KeyValuePair<double, bool>>();
            string dossierImages = Path.Combine(Path.GetDirectoryName(journal), Path.GetFileNameWithoutExtension(journal) + "-images");
            Directory.CreateDirectory(dossierImages);

            for (int s = 0; s < scenes; s++)
            {
                int cols = rnd.Next(3, 6), lignes = rnd.Next(1, 4);
                int taille = rnd.Next(52, 100), ecart = rnd.Next(4, 12);
                bool texteNom = rnd.NextDouble() < 0.35;
                int hCase = texteNom ? taille + taille / 4 : taille;
                int w = cols * (taille + ecart), h = lignes * (hCase + ecart);
                var verite = new Entree[cols * lignes];
                using (var bmp = new Bitmap(w, h))
                {
                    using (var g = Graphics.FromImage(bmp))
                    {
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                        var fondZone = Color.FromArgb(rnd.Next(20, 90), rnd.Next(20, 90), rnd.Next(30, 110));
                        g.Clear(fondZone);
                        var fondCase = Color.FromArgb(rnd.Next(120, 240), rnd.Next(120, 240), rnd.Next(120, 240));
                        for (int l = 0; l < lignes; l++)
                            for (int c = 0; c < cols; c++)
                            {
                                var rc = new Rectangle(c * (taille + ecart) + ecart / 2, l * (hCase + ecart) + ecart / 2, taille, hCase);
                                bool vide = rnd.NextDouble() < 0.15;
                                var e = vide ? null : dispo[rnd.Next(dispo.Count)];
                                if (e != null) e = premiere[e.Asset];
                                verite[l * cols + c] = e;
                                var fc = (e != null && e.Variante.Contains("shiny")) ? Color.FromArgb(235, 190, 70) : fondCase;
                                using (var br = new LinearGradientBrush(rc, Clair(fc, 18), Clair(fc, -18), 90f))
                                using (var path = Arrondi(rc, taille / 7))
                                    g.FillPath(br, path);
                                if (e == null) continue;
                                using (var ic = Detecteur.ChargerBitmap(Reseau.CheminIcone(e.Asset)))
                                {
                                    double k = 0.74 + rnd.NextDouble() * 0.18;
                                    int t = (int)(taille * k);
                                    int ox = rc.X + (taille - t) / 2 + rnd.Next(-2, 3), oy = rc.Y + (taille - t) / 2 + rnd.Next(-2, 3);
                                    g.DrawImage(ic, new Rectangle(ox, oy, t, t));
                                }
                                if (rnd.NextDouble() < 0.4)
                                    Contour(g, "x" + rnd.Next(2, 20), new Font("Segoe UI", Math.Max(7, taille / 7), FontStyle.Bold), rc.Right - taille / 3, rc.Y + taille - taille / 4);
                                if (texteNom)
                                    Contour(g, e.Nom.Length > 12 ? e.Nom.Substring(0, 12) : e.Nom, new Font("Segoe UI", Math.Max(6, taille / 9), FontStyle.Bold), rc.X + 3, rc.Y + taille);
                            }
                    }
                    // dégradation : léger flou de mise à l'échelle + bruit
                    Bitmap deg = bmp;
                    if (rnd.NextDouble() < 0.5)
                    {
                        double f = 0.8 + rnd.NextDouble() * 0.15;
                        using (var petit = new Bitmap(bmp, (int)(w * f), (int)(h * f)))
                            deg = new Bitmap(petit, w, h);
                    }
                    var px = Pixels.De(deg);
                    for (int i = 0; i < px.P.Length; i++)
                    {
                        int c = px.P[i], n = rnd.Next(-5, 6);
                        int r = Clamp(((c >> 16) & 255) + n), gg = Clamp(((c >> 8) & 255) + n), b = Clamp((c & 255) + n);
                        px.P[i] = (255 << 24) | (r << 16) | (gg << 8) | b;
                    }
                    if (s < 6) using (var b = px.VersBitmap()) b.Save(Path.Combine(dossierImages, "scene" + s + ".png"));

                    int gc, gl;
                    Detecteur.DevinerGrille(px, out gc, out gl);
                    if (gc == cols && gl == lignes) grillesJustes++;
                    else L(string.Format("  scène {0} : grille devinée {1}×{2}, attendue {3}×{4} (case {5}px, écart {6})", s, gc, gl, cols, lignes, taille, ecart));

                    var zone = new Zone { Rect = new Rectangle(0, 0, w, h), Colonnes = cols, Lignes = lignes };
                    for (int l = 0; l < lignes; l++)
                        for (int c = 0; c < cols; c++)
                        {
                            var rc = zone.Case(c, l);
                            var t0 = Stopwatch.StartNew();
                            var r = det.AnalyserSansCache(px.Sous(rc));
                            tempsTotal += t0.Elapsed.TotalMilliseconds;
                            var v = verite[l * cols + c];
                            cases++;
                            if (v == null)
                            {
                                vides++;
                                if (r.Vide) videsJustes++;
                                else erreurs.Add(string.Format("scène {0} : case vide lue comme {1} ({2:0.00}) fg {3:0.00} tex {4:0.000}", s, r.Nom, r.Confiance, r.Fg, r.Texture));
                                continue;
                            }
                            bool ok = !r.Vide && r.Nom == v.Nom && r.Variante == v.Variante;
                            if (ok) justes++;
                            confs.Add(new KeyValuePair<double, bool>(r.Confiance, ok));
                            bool sur = r.Confiance >= 0.5 && !r.Vide;
                            if (sur) { surs++; if (!ok) sursFaux++; }
                            else { douteux++; if (ok) douteuxJustes++; }
                            if (!ok)
                            {
                                int rang = r.Top.FindIndex(t => t.Nom == v.Nom && t.Variante == v.Variante);
                                erreurs.Add(string.Format("scène {0} ({1}px{2}) : {3} [{4}] lu {5} [{6}] conf {7:0.00} score {8:0.000} fg {9:0.00} tex {10:0.000} rang vrai {11}",
                                    s, taille, texteNom ? ", nom" : "", v.Nom, v.Variante, r.Vide ? "VIDE" : r.Nom, r.Variante, r.Confiance, r.Score, r.Fg, r.Texture, rang)
                                    + "  " + det.Diagnostic(px.Sous(rc), v.Nom, v.Variante));
                                if (erreurs.Count <= 8) using (var b = px.Sous(rc).VersBitmap()) b.Save(Path.Combine(dossierImages, "erreur" + erreurs.Count + ".png"));
                            }
                        }
                    if (deg != bmp) deg.Dispose();
                }
            }
            int pleines = cases - vides;
            L("");
            L(string.Format("Scènes : {0}   cases : {1} (dont {2} vides)", scenes, cases, vides));
            L(string.Format("Grilles devinées : {0}/{1}", grillesJustes, scenes));
            L(string.Format("Pets reconnus : {0}/{1} = {2:0.0} %", justes, pleines, 100.0 * justes / Math.Max(1, pleines)));
            L(string.Format("Cases vides reconnues : {0}/{1}", videsJustes, vides));
            L(string.Format("Réponses « sûres » : {0}, dont fausses : {1}", surs, sursFaux));
            L(string.Format("Réponses « à vérifier » : {0}, dont justes quand même : {1}", douteux, douteuxJustes));
            L(string.Format("Temps moyen par case : {0:0.0} ms", tempsTotal / Math.Max(1, cases)));
            foreach (double seuil in new[] { 0.5, 0.6, 0.7, 0.75, 0.8 })
                L(string.Format("  seuil {0:0.00} : justes sous le seuil {1}, fausses au-dessus {2}", seuil,
                    confs.Count(k => k.Value && k.Key < seuil), confs.Count(k => !k.Value && k.Key >= seuil)));
            L("");
            foreach (var e in erreurs.Take(60)) L(e);
        }

        static int Clamp(int v) { return v < 0 ? 0 : v > 255 ? 255 : v; }
        static Color Clair(Color c, int d) { return Color.FromArgb(Clamp(c.R + d), Clamp(c.G + d), Clamp(c.B + d)); }

        static GraphicsPath Arrondi(Rectangle r, int rayon)
        {
            var p = new GraphicsPath();
            int d = rayon * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        static void Contour(Graphics g, string t, Font f, int x, int y)
        {
            using (f)
            {
                for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++)
                        if (dx != 0 || dy != 0) g.DrawString(t, f, Brushes.Black, x + dx, y + dy);
                g.DrawString(t, f, Brushes.White, x, y);
            }
        }
    }
}
