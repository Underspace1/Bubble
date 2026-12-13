// Thème (palette alignée sur la web app), polices, dessin de base et icônes de pets pour l'overlay.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Bulle
{
    static class Theme
    {
        public static readonly Color Fond = Color.FromArgb(11, 11, 11);
        public static readonly Color Panneau = Color.FromArgb(24, 24, 24);
        public static readonly Color Panneau2 = Color.FromArgb(32, 32, 32);
        public static readonly Color Bord = Color.FromArgb(41, 41, 41);
        public static readonly Color Texte = Color.FromArgb(240, 240, 243);
        public static readonly Color Doux = Color.FromArgb(168, 168, 168);
        public static readonly Color Pale = Color.FromArgb(110, 110, 118);
        public static readonly Color Accent = Color.FromArgb(79, 150, 255);
        public static readonly Color Vert = Color.FromArgb(92, 214, 154);
        public static readonly Color Rouge = Color.FromArgb(242, 120, 130);
        public static readonly Color Ambre = Color.FromArgb(244, 184, 94);
        public static readonly Color Etoile = Color.FromArgb(255, 202, 115);

        public static float Echelle = 1f;
        public static int D(double v) { return (int)Math.Round(v * Echelle); }

        static readonly Dictionary<string, Font> polices = new Dictionary<string, Font>();
        static string familleTexte, familleTitre, familleGras, familleIcones;

        public static void Init()
        {
            using (var b = new Bitmap(1, 1))
            using (var g = Graphics.FromImage(b)) Echelle = g.DpiX / 96f;
            var noms = new HashSet<string>(new InstalledFontCollection().Families.Select(f => f.Name));
            familleTexte = noms.Contains("Segoe UI Variable Text") ? "Segoe UI Variable Text" : "Segoe UI";
            familleTitre = noms.Contains("Segoe UI Variable Text Semibold") ? "Segoe UI Variable Text Semibold" : "Segoe UI Semibold";
            familleGras = noms.Contains("Segoe UI Variable Display") ? "Segoe UI Variable Display" : "Segoe UI";
            familleIcones = noms.Contains("Segoe Fluent Icons") ? "Segoe Fluent Icons" : "Segoe MDL2 Assets";
            // Icônes Phosphor (police livrée dans web\fonts) ; repli sur les glyphes Windows si elle manque
            string racine = AppDomain.CurrentDomain.BaseDirectory;
            foreach (var p in new[] { Path.Combine(racine, @"web\fonts\Phosphor-Light.ttf"), Path.Combine(racine, @"..\web\fonts\Phosphor-Light.ttf") })
                if (File.Exists(p))
                {
                    try { phosphor = new PrivateFontCollection(); phosphor.AddFontFile(Path.GetFullPath(p)); break; }
                    catch { phosphor = null; }
                }
        }

        static PrivateFontCollection phosphor;
        public static bool Phosphor { get { return phosphor != null && phosphor.Families.Length > 0; } }

        static Font Get(string fam, float pt, FontStyle st)
        {
            string k = fam + "|" + pt + "|" + st;
            Font f;
            lock (polices) if (!polices.TryGetValue(k, out f)) polices[k] = f = new Font(fam, pt, st);
            return f;
        }

        public static Font P(float pt) { return Get(familleTexte, pt, FontStyle.Regular); }
        public static Font Gras(float pt) { return Get(familleTitre, pt, FontStyle.Regular); }
        public static Font Chiffre(float pt) { return Get(familleGras, pt, FontStyle.Bold); }
        public static Font Ic(float pt)
        {
            if (!Phosphor) return Get(familleIcones, pt, FontStyle.Regular);
            string k = "phosphor|" + pt;
            Font f;
            lock (polices) if (!polices.TryGetValue(k, out f)) polices[k] = f = new Font(phosphor.Families[0], pt * 1.08f, FontStyle.Regular);
            return f;
        }

        // Glyphes des icônes : Phosphor Icons (licence MIT) — repli sur Segoe Fluent Icons si la police manque
        static string G(int phosphorCode, int segoeCode) { return ((char)(Phosphor ? phosphorCode : segoeCode)).ToString(); }
        public static string GPause { get { return G(0xe39e, 0xE769); } }
        public static string GLecture { get { return G(0xe3d0, 0xE768); } }
        public static string GCible { get { return G(0xe1d6, 0xF272); } }
        public static string GFermer { get { return G(0xe4f6, 0xE711); } }
        public static string GSauver { get { return G(0xe248, 0xE74E); } }
        public static string GApp { get { return G(0xe5de, 0xE7C4); } }
        public static string GOk { get { return G(0xe182, 0xE73E); } }
        public static string GCouches { get { return G(0xe466, 0xE7C4); } }
        public static string GMaison { get { return G(0xe2c2, 0xE80F); } }
        public static string GDiamant { get { return G(0xe1ec, 0xE8FD); } }
        public static string GMarche { get { return G(0xe156, 0xE9D9); } }
        public static string GCalcul { get { return G(0xe538, 0xE8EF); } }
        public static string GPaquet { get { return G(0xe390, 0xE7B8); } }
        public static string GReglages { get { return G(0xe434, 0xE713); } }
        public static string GLoupe { get { return G(0xe30c, 0xE721); } }
        public static string GQuitter { get { return G(0xe3da, 0xE7E8); } }

        public static GraphicsPath Arrondi(RectangleF r, float rayon)
        {
            var p = new GraphicsPath();
            float d = Math.Min(rayon * 2, Math.Min(r.Width, r.Height));
            if (d <= 1) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Remplir(Graphics g, Color c, RectangleF r, float rayon)
        {
            using (var p = Arrondi(r, rayon)) using (var b = new SolidBrush(c)) g.FillPath(b, p);
        }

        public static void Contour(Graphics g, Color c, RectangleF r, float rayon, float ep = 1f)
        {
            using (var p = Arrondi(r, rayon)) using (var pen = new Pen(c, ep)) g.DrawPath(pen, p);
        }

        public static void Qualite(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        }

        public static void Ecrire(Graphics g, string t, Font f, Color c, Rectangle r, TextFormatFlags fl)
        {
            var extra = t != null && t.Length == 1 ? TextFormatFlags.NoPadding | TextFormatFlags.NoClipping : TextFormatFlags.EndEllipsis;
            TextRenderer.DrawText(g, t, f, r, c, fl | TextFormatFlags.NoPrefix | extra);
        }

        public static void Gauche(Graphics g, string t, Font f, Color c, Rectangle r) { Ecrire(g, t, f, c, r, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine); }
        public static void Centre(Graphics g, string t, Font f, Color c, Rectangle r) { Ecrire(g, t, f, c, r, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine); }
        public static Size Mesure(string t, Font f) { return TextRenderer.MeasureText(t, f, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix); }

        public static Color VerdictCouleur(int v) { return v > 0 ? Vert : v < 0 ? Rouge : Ambre; }

        public static Color Variante(string v)
        {
            string b = Variantes.Base(v ?? "normal");
            if (b == "shiny") return Color.FromArgb(255, 214, 102);
            if (b == "mythic") return Color.FromArgb(236, 120, 200);
            if (b == "shinymythic") return Color.FromArgb(255, 160, 110);
            return Doux;
        }

        public static Icon IconeAppli()
        {
            try { var i = Icon.ExtractAssociatedIcon(Application.ExecutablePath); if (i != null) return i; } catch { }
            using (var b = new Bitmap(64, 64))
            {
                using (var g = Graphics.FromImage(b))
                {
                    Qualite(g);
                    g.Clear(Color.Transparent);
                    using (var br = new SolidBrush(Accent)) g.FillEllipse(br, 4, 4, 56, 56);
                    using (var br = new SolidBrush(Color.FromArgb(120, 255, 255, 255))) g.FillEllipse(br, 16, 14, 14, 10);
                }
                return Icon.FromHandle(b.GetHicon());
            }
        }
    }

    // Icônes de pets redimensionnées, gardées en mémoire.
    static class Vignettes
    {
        static readonly Dictionary<long, Bitmap> cache = new Dictionary<long, Bitmap>();
        static readonly LinkedList<long> ordre = new LinkedList<long>();

        public static Bitmap Get(long asset, int taille)
        {
            if (asset <= 0) return null;
            long cle = asset * 1000 + taille;
            Bitmap b;
            lock (cache)
            {
                if (cache.TryGetValue(cle, out b)) return b;
                string p = Reseau.CheminIcone(asset);
                if (!File.Exists(p)) return null;
                try
                {
                    using (var src = Detecteur.ChargerBitmap(p))
                    {
                        b = new Bitmap(taille, taille, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                        using (var g = Graphics.FromImage(b))
                        {
                            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                            g.DrawImage(src, 0, 0, taille, taille);
                        }
                    }
                }
                catch { return null; }
                cache[cle] = b;
                ordre.AddLast(cle);
                if (ordre.Count > 400)
                {
                    long vieux = ordre.First.Value;
                    ordre.RemoveFirst();
                    Bitmap v;
                    if (cache.TryGetValue(vieux, out v)) { cache.Remove(vieux); v.Dispose(); }
                }
                return b;
            }
        }

        // Asset de l'icône d'un pet dans une variante (XL : l'image de la base).
        public static long AssetDe(Catalogue c, string nom, string variante)
        {
            if (c == null || nom == null) return 0;
            Pet p;
            if (!c.ParNom.TryGetValue(nom, out p)) return 0;
            VarInfo v;
            if (p.Var.TryGetValue(variante ?? "normal", out v) && v.Asset > 0 && File.Exists(Reseau.CheminIcone(v.Asset))) return v.Asset;
            if (p.Var.TryGetValue(Variantes.Base(variante ?? "normal"), out v) && v.Asset > 0) return v.Asset;
            return 0;
        }
    }
}
