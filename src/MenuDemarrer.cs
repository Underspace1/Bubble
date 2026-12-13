// Mini-menu de démarrage : panneau animé qui s'ouvre au-dessus de la zone de notification (clic sur l'icône).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Bulle
{
    class MenuDemarrer : Form
    {
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);

        const int Marge = 20;
        readonly Timer horloge = new Timer { Interval = 15 };
        readonly Stopwatch chrono = Stopwatch.StartNew();
        double dernier;
        float ouverture;          // 0 fermé → 1 ouvert
        bool fermeture;
        readonly List<KeyValuePair<RectangleF, string>> zones = new List<KeyValuePair<RectangleF, string>>();
        string survol;
        Bitmap avatar;
        Rectangle place;
        static readonly Color Rose = Color.FromArgb(255, 95, 162);

        public MenuDemarrer()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            Text = "Bulle — menu";
            KeyPreview = true;
            horloge.Tick += (s, e) => Avancer();
        }

        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ExStyle |= Couche.WS_EX_LAYERED | Couche.WS_EX_TOOLWINDOW | Couche.WS_EX_TOPMOST; return cp; }
        }

        int L { get { return Theme.D(380); } }
        int H { get { return Theme.D(492); } }

        public void Basculer() { if (Visible && !fermeture) Fermer(); else Ouvrir(); }

        public void Ouvrir()
        {
            Rafraichir();
            var wa = Screen.PrimaryScreen.WorkingArea;
            place = new Rectangle(wa.Right - L - 2 * Marge + Theme.D(8), wa.Bottom - H - 2 * Marge + Theme.D(8), L + 2 * Marge, H + 2 * Marge);
            fermeture = false;
            if (!Visible) { ouverture = 0; Show(); }
            SetForegroundWindow(Handle);
            Activate();
            dernier = chrono.Elapsed.TotalSeconds;
            horloge.Start();
        }

        public void Fermer() { if (!Visible) return; fermeture = true; dernier = chrono.Elapsed.TotalSeconds; horloge.Start(); }

        public void Rafraichir()
        {
            if (avatar != null) { avatar.Dispose(); avatar = null; }
            try { if (Compte.Lie && File.Exists(Compte.Avatar)) avatar = Detecteur.ChargerBitmap(Compte.Avatar); } catch { }
            if (Visible) Dessiner();
        }

        protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); Fermer(); }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Fermer(); base.OnKeyDown(e); }

        void Avancer()
        {
            double t = chrono.Elapsed.TotalSeconds; float dt = (float)Math.Min(0.05, t - dernier); dernier = t;
            ouverture = Math.Max(0, Math.Min(1, ouverture + (fermeture ? -dt / 0.14f : dt / 0.36f)));
            Dessiner();
            if (fermeture && ouverture <= 0) { horloge.Stop(); Hide(); fermeture = false; }
            else if (!fermeture && ouverture >= 1) horloge.Stop();
        }

        void Dessiner()
        {
            if (!IsHandleCreated) return;
            float k = 1 - (float)Math.Pow(1 - ouverture, 3);
            using (var b = Rendre(k)) Couche.Appliquer(Handle, b, new Point(place.X, place.Y + (fermeture ? (int)((1 - k) * Theme.D(14)) : 0)));
        }

        // --render : fixe l'avancement de l'ouverture
        public float Ouverture { get { return ouverture; } set { ouverture = value; } }

        // ---------- rendu ----------

        public Bitmap Rendre(float a)
        {
            var b = new Bitmap(L + 2 * Marge, H + 2 * Marge, PixelFormat.Format32bppArgb);
            zones.Clear();
            using (var g = Graphics.FromImage(b))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(Color.Transparent);
                if (a <= 0.01f) return b;
                // ouverture « gelée » : le panneau gonfle depuis le coin de l'horloge avec un petit rebond
                if (!fermeture && ouverture < 1)
                {
                    float o = ouverture, s = 1.70158f * 1.4f, u = o - 1;
                    float rebond = 1 + (s + 1) * u * u * u + s * u * u;           // dépasse légèrement 1
                    float sx = 0.9f + 0.1f * rebond, sy = 0.84f + 0.16f * (1 + 1.25f * u * u * u + 0.25f * u * u);
                    g.TranslateTransform(Marge + L, Marge + H);
                    g.ScaleTransform(sx, sy);
                    g.TranslateTransform(-(Marge + L), -(Marge + H));
                }
                var c = new RectangleF(Marge, Marge, L, H);
                Couche.Ombre(g, c, Theme.D(16), a, Theme.D(18));
                Theme.Remplir(g, Color.FromArgb((int)(246 * a), 17, 17, 20), c, Theme.D(16));
                Theme.Contour(g, Color.FromArgb((int)(36 * a), 255, 255, 255), c, Theme.D(16));
                float x = c.X + Theme.D(18), y = c.Y + Theme.D(18), w = c.Width - Theme.D(36);

                // --- en-tête : compte
                var ra = new RectangleF(x, y, Theme.D(48), Theme.D(48));
                if (avatar != null)
                {
                    using (var p = new GraphicsPath()) { p.AddEllipse(ra); var st = g.Save(); g.SetClip(p); Image(g, avatar, ra, a); g.Restore(st); }
                    using (var pen = new Pen(Couche.Alpha(Rose, a), Theme.D(2))) g.DrawEllipse(pen, ra);
                }
                else
                {
                    var ic = Theme.IconeAppli();
                    using (var bi = ic.ToBitmap()) Image(g, bi, ra, a);
                }
                string titre = Compte.Lie ? "Salut, " + Compte.Nom : "Bulle";
                Couche.Texte(g, titre, Theme.Chiffre(13f), Couche.Alpha(Theme.Texte, a), ra.Right + Theme.D(12), y + Theme.D(3));
                var zc = new RectangleF(ra.Right + Theme.D(10), y + Theme.D(26), w - Theme.D(60), Theme.D(22));
                string sous;
                if (Compte.Lie)
                {
                    var d = Compte.Donnees;
                    sous = "@" + Json.S(Json.G(d, "username")) + (Json.G(d, "rank") != null ? "  ·  rang #" + Json.N(Json.G(d, "rank"), 0) : "");
                    Couche.Texte(g, sous, Theme.P(8.5f), Couche.Alpha(Theme.Doux, a), zc.X + Theme.D(2), zc.Y + Theme.D(3));
                }
                else
                {
                    zones.Add(new KeyValuePair<RectangleF, string>(zc, "page:parametres"));
                    Couche.Texte(g, "Lier mon compte Roblox  ›", Theme.Gras(8.5f), Couche.Alpha(survol == "page:parametres" ? Color.FromArgb(255, 143, 192) : Rose, a), zc.X + Theme.D(2), zc.Y + Theme.D(3));
                }
                y += Theme.D(66);

                // --- chiffres clés
                double inv = Appli.Cat == null ? 0 : Appli.Inventaire.Sum(l => { var e = Appli.Cat.Trouver(l.Nom, l.Variante); return e == null ? 0 : e.Valeur * l.Quantite; });
                var chiffres = new List<KeyValuePair<string, string>>
                {
                    new KeyValuePair<string, string>("Inventaire", Fmt.Court(inv)),
                    new KeyValuePair<string, string>(Compte.Lie ? "Value bgsi.io" : "Pets", Compte.Lie ? Fmt.Court(Json.N(Json.G(Compte.Donnees, "inventory_value"), 0)) : Appli.Inventaire.Sum(l => l.Quantite).ToString()),
                    new KeyValuePair<string, string>("Trades", Appli.Historique.Count.ToString())
                };
                float cw = (w - Theme.D(16)) / 3;
                for (int i = 0; i < 3; i++)
                {
                    var r = new RectangleF(x + i * (cw + Theme.D(8)), y, cw, Theme.D(54));
                    Theme.Remplir(g, Color.FromArgb((int)(255 * a), 26, 26, 30), r, Theme.D(10));
                    Couche.Texte(g, chiffres[i].Key, Theme.P(7.5f), Couche.Alpha(Theme.Pale, a), r.X + Theme.D(12), r.Y + Theme.D(8));
                    Couche.Texte(g, chiffres[i].Value, Theme.Chiffre(13f), Couche.Alpha(Theme.Texte, a), r.X + Theme.D(11), r.Y + Theme.D(23));
                }
                y += Theme.D(66);

                // --- overlay
                var ro = new RectangleF(x, y, w, Theme.D(60));
                zones.Add(new KeyValuePair<RectangleF, string>(ro, "overlay"));
                bool on = Appli.OverlayVisible;
                Theme.Remplir(g, Color.FromArgb((int)(255 * a), survol == "overlay" ? 34 : 26, survol == "overlay" ? 34 : 26, survol == "overlay" ? 40 : 30), ro, Theme.D(12));
                Couche.Texte(g, Theme.GCouches, Theme.Ic(14f), Couche.Alpha(on ? Theme.Vert : Theme.Doux, a), ro.X + Theme.D(16), ro.Y + Theme.D(19));
                Couche.Texte(g, "Overlay de trade", Theme.Gras(10f), Couche.Alpha(Theme.Texte, a), ro.X + Theme.D(48), ro.Y + Theme.D(11));
                string etat = !on ? "Ctrl + Maj + B" : Appli.EnPause ? "En pause" : Appli.Reg.ZoneDonne == null ? "À calibrer" : "Actif en haut de l'écran";
                Couche.Texte(g, etat, Theme.P(8f), Couche.Alpha(on && !Appli.EnPause ? Theme.Vert : Theme.Pale, a), ro.X + Theme.D(48), ro.Y + Theme.D(32));
                var sw = new RectangleF(ro.Right - Theme.D(58), ro.Y + Theme.D(19), Theme.D(42), Theme.D(22));
                Theme.Remplir(g, Couche.Alpha(on ? Theme.Accent : Color.FromArgb(58, 58, 64), a), sw, sw.Height / 2);
                using (var br = new SolidBrush(Couche.Alpha(Color.White, a)))
                    g.FillEllipse(br, on ? sw.Right - Theme.D(19) : sw.X + Theme.D(3), sw.Y + Theme.D(3), Theme.D(16), Theme.D(16));
                y += Theme.D(72);

                // --- tuiles
                var tuiles = new[]
                {
                    new[] { "accueil", Theme.GMaison, "Accueil" }, new[] { "values", Theme.GDiamant, "Values" }, new[] { "marche", Theme.GMarche, "Marché" },
                    new[] { "calculateur", Theme.GCalcul, "Calculateur" }, new[] { "inventaire", Theme.GPaquet, "Inventaire" }, new[] { "parametres", Theme.GReglages, "Paramètres" }
                };
                float tw = (w - Theme.D(16)) / 3, th = Theme.D(78);
                for (int i = 0; i < tuiles.Length; i++)
                {
                    var r = new RectangleF(x + (i % 3) * (tw + Theme.D(8)), y + (i / 3) * (th + Theme.D(8)), tw, th);
                    string id = "page:" + tuiles[i][0];
                    zones.Add(new KeyValuePair<RectangleF, string>(r, id));
                    bool s = survol == id;
                    Theme.Remplir(g, Color.FromArgb((int)(255 * a), s ? 36 : 26, s ? 36 : 26, s ? 42 : 30), r, Theme.D(12));
                    if (s) Theme.Contour(g, Couche.Alpha(Color.FromArgb(70, 255, 255, 255), a), r, Theme.D(12));
                    Couche.Texte(g, tuiles[i][1], Theme.Ic(16f), Couche.Alpha(s ? Rose : Theme.Texte, a), r.X + r.Width / 2, r.Y + Theme.D(16), 1);
                    Couche.Texte(g, tuiles[i][2], Theme.Gras(8.5f), Couche.Alpha(Theme.Doux, a), r.X + r.Width / 2, r.Y + Theme.D(50), 1);
                }
                y += 2 * th + Theme.D(16);

                // --- actions
                var actions = new[] { new[] { "calibrer", Theme.GCible, "Calibrer les zones" }, new[] { "page:values?chercher", Theme.GLoupe, "Chercher un pet" } };
                float aw = (w - Theme.D(8)) / 2;
                for (int i = 0; i < 2; i++)
                {
                    var r = new RectangleF(x + i * (aw + Theme.D(8)), y, aw, Theme.D(40));
                    zones.Add(new KeyValuePair<RectangleF, string>(r, actions[i][0]));
                    bool s = survol == actions[i][0];
                    Theme.Remplir(g, Color.FromArgb((int)(255 * a), s ? 36 : 26, s ? 36 : 26, s ? 42 : 30), r, Theme.D(10));
                    Couche.Texte(g, actions[i][1], Theme.Ic(10f), Couche.Alpha(Theme.Texte, a), r.X + Theme.D(14), r.Y + Theme.D(13));
                    Couche.Texte(g, actions[i][2], Theme.P(9f), Couche.Alpha(Theme.Texte, a), r.X + Theme.D(36), r.Y + Theme.D(11));
                }

                // --- pied
                float yp = c.Bottom - Theme.D(40);
                using (var pen = new Pen(Color.FromArgb((int)(26 * a), 255, 255, 255))) g.DrawLine(pen, c.X, yp - Theme.D(6), c.Right, yp - Theme.D(6));
                Couche.Texte(g, "Bulle " + Program.Version, Theme.P(8f), Couche.Alpha(Theme.Pale, a), x, yp + Theme.D(6));
                var rq = new RectangleF(c.Right - Theme.D(18) - Theme.D(96), yp, Theme.D(96), Theme.D(30));
                zones.Add(new KeyValuePair<RectangleF, string>(rq, "quitter"));
                if (survol == "quitter") Theme.Remplir(g, Couche.Alpha(Color.FromArgb(40, 242, 120, 130), a), rq, Theme.D(8));
                Couche.Texte(g, Theme.GQuitter, Theme.Ic(10f), Couche.Alpha(survol == "quitter" ? Theme.Rouge : Theme.Doux, a), rq.X + Theme.D(12), rq.Y + Theme.D(10));
                Couche.Texte(g, "Quitter", Theme.P(9f), Couche.Alpha(survol == "quitter" ? Theme.Rouge : Theme.Doux, a), rq.X + Theme.D(34), rq.Y + Theme.D(7));
            }
            return b;
        }

        static void Image(Graphics g, Bitmap bm, RectangleF r, float a)
        {
            using (var ia = new ImageAttributes())
            {
                ia.SetColorMatrix(new ColorMatrix { Matrix33 = a });
                g.DrawImage(bm, Rectangle.Round(r), 0, 0, bm.Width, bm.Height, GraphicsUnit.Pixel, ia);
            }
        }

        // ---------- souris ----------

        protected override void OnMouseMove(MouseEventArgs e)
        {
            string s = zones.Where(z => z.Key.Contains(e.Location)).Select(z => z.Value).FirstOrDefault();
            if (s != survol) { survol = s; Cursor = s != null ? Cursors.Hand : Cursors.Default; Dessiner(); }
        }

        protected override void OnMouseLeave(EventArgs e) { survol = null; Dessiner(); base.OnMouseLeave(e); }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            string id = zones.Where(z => z.Key.Contains(e.Location)).Select(z => z.Value).FirstOrDefault();
            if (id == null) return;
            if (id == "overlay") { Appli.BasculerOverlay(); Dessiner(); return; }
            Fermer();
            if (id == "quitter") Appli.Quitter();
            else if (id == "calibrer") Appli.Calibrer(false);
            else if (id.StartsWith("page:")) Appli.OuvrirApp(id.Substring(5));
        }
    }
}
