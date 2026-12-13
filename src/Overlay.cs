// Overlay : bandeau animé en haut de l'écran + étiquettes posées sur les cases du jeu.
// Fenêtres « en couche » à transparence réelle (UpdateLayeredWindow), redessinées image par image
// pendant les animations, exclues des captures d'écran (elles ne gênent jamais la détection).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Bulle
{
    static class Couche
    {
        [StructLayout(LayoutKind.Sequential)] struct PT { public int X, Y; public PT(int x, int y) { X = x; Y = y; } }
        [StructLayout(LayoutKind.Sequential)] struct SZ { public int W, H; public SZ(int w, int h) { W = w; H = h; } }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] struct BLEND { public byte Op, Flags, Alpha, Format; }
        [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dst, ref PT pos, ref SZ sz, IntPtr src, ref PT srcPos, int key, ref BLEND b, int flags);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
        [DllImport("user32.dll")] public static extern bool SetWindowDisplayAffinity(IntPtr h, uint a);
        public const int WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000, WS_EX_TOPMOST = 0x8, WS_EX_TRANSPARENT = 0x20, WS_EX_LAYERED = 0x80000;

        public static void Appliquer(IntPtr fenetre, Bitmap b, Point pos)
        {
            IntPtr ecran = GetDC(IntPtr.Zero), mem = CreateCompatibleDC(ecran), hb = IntPtr.Zero, ancien = IntPtr.Zero;
            try
            {
                hb = b.GetHbitmap(Color.FromArgb(0));
                ancien = SelectObject(mem, hb);
                var p = new PT(pos.X, pos.Y); var s = new SZ(b.Width, b.Height); var o = new PT(0, 0);
                var bl = new BLEND { Op = 0, Flags = 0, Alpha = 255, Format = 1 };
                UpdateLayeredWindow(fenetre, ecran, ref p, ref s, mem, ref o, 0, ref bl, 2);
            }
            finally
            {
                ReleaseDC(IntPtr.Zero, ecran);
                if (hb != IntPtr.Zero) { SelectObject(mem, ancien); DeleteObject(hb); }
                DeleteDC(mem);
            }
        }

        public static void ExclureDesCaptures(IntPtr h)
        {
            try { if (!SetWindowDisplayAffinity(h, 0x11)) SetWindowDisplayAffinity(h, 0x1); } catch { }
        }

        public static void Texte(Graphics g, string t, Font f, Color c, float x, float y, int align = 0)
        {
            // align : 0 gauche, 1 centre, 2 droite (x = point d'ancrage)
            using (var b = new SolidBrush(c))
            {
                var fmt = StringFormat.GenericTypographic;
                if (align != 0)
                {
                    float w = g.MeasureString(t, f, PointF.Empty, fmt).Width;
                    x -= align == 1 ? w / 2 : w;
                }
                g.DrawString(t, f, b, x, y, fmt);
            }
        }

        public static float Largeur(Graphics g, string t, Font f) { return g.MeasureString(t, f, PointF.Empty, StringFormat.GenericTypographic).Width; }

        public static Color Melange(Color a, Color b, float t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return Color.FromArgb((int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        public static Color Alpha(Color c, float a) { return Color.FromArgb(Math.Max(0, Math.Min(255, (int)(c.A * a))), c.R, c.G, c.B); }

        // Ombre douce : rectangles arrondis concentriques de faible opacité
        public static void Ombre(Graphics g, RectangleF r, float rayon, float force, int etendue)
        {
            for (int i = etendue; i >= 1; i -= 2)
            {
                var o = RectangleF.Inflate(r, i, i);
                o.Offset(0, i * 0.35f);
                float a = force * (1f - i / (float)(etendue + 1)) * 0.16f;
                using (var p = Theme.Arrondi(o, rayon + i)) using (var b = new SolidBrush(Color.FromArgb((int)(255 * a), 0, 0, 0))) g.FillPath(b, p);
            }
        }
    }

    // Valeur animée par un ressort amorti (taille) ou un lissage exponentiel (chiffres, couleurs).
    class Ressort
    {
        public float X, V, Cible;
        public Ressort(float x) { X = Cible = x; }
        public void Pas(float dt, float raideur = 210f)
        {
            float amort = 2f * (float)Math.Sqrt(raideur) * 0.92f;
            V += ((Cible - X) * raideur - V * amort) * dt;
            X += V * dt;
            if (Math.Abs(Cible - X) < 0.05f && Math.Abs(V) < 0.5f) { X = Cible; V = 0; }
        }
        public bool Stable { get { return X == Cible && V == 0; } }
        public void Finir() { X = Cible; V = 0; }
    }

    class Lisse
    {
        public double X, Cible;
        public void Pas(float dt, float vitesse = 9f)
        {
            X += (Cible - X) * (1 - Math.Exp(-vitesse * dt));
            if (Math.Abs(Cible - X) <= Math.Max(0.5, Math.Abs(Cible) * 0.0005)) X = Cible;
        }
        public bool Stable { get { return X == Cible; } }
    }

    class Bandeau : Form
    {
        const int Marge = 22;          // place pour l'ombre
        EtatTrade etat;
        bool enTrade;
        string message = "", flash;
        DateTime flashJusque;

        readonly Ressort w = new Ressort(260), h = new Ressort(40), etendu = new Ressort(0), opacite = new Ressort(0), toast = new Ressort(0);
        readonly Lisse ecart = new Lisse(), donne = new Lisse(), recoit = new Lisse(), ratio = new Lisse { X = 0.5, Cible = 0.5 }, mode = new Lisse();
        Color couleur = Theme.Ambre, couleurCible = Theme.Ambre;
        readonly Dictionary<string, float> apparition = new Dictionary<string, float>();
        readonly Timer horloge = new Timer { Interval = 15 };
        readonly Stopwatch chrono = Stopwatch.StartNew();
        double dernier;
        float pulsation;
        bool survol, masquage;
        Point posSouris; bool appui, glisse; Point origineGlisse, decalageGlisse;
        readonly List<KeyValuePair<RectangleF, string>> zones = new List<KeyValuePair<RectangleF, string>>();
        Rectangle place; // position actuelle de la fenêtre à l'écran

        public Bandeau()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            Text = "Bulle — overlay";
            horloge.Tick += (s, e) => Image_();
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= Couche.WS_EX_LAYERED | Couche.WS_EX_TOOLWINDOW | Couche.WS_EX_TOPMOST | Couche.WS_EX_NOACTIVATE;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Couche.ExclureDesCaptures(Handle); }

        // ---------- pilotage ----------

        public void Montrer()
        {
            masquage = false;
            if (!Visible) { opacite.X = 0; Show(); }
            opacite.Cible = 1;
            Rafraichir();
        }

        public void Masquer(bool immediat = false)
        {
            if (immediat || !Visible) { Hide(); horloge.Stop(); return; }
            masquage = true;
            opacite.Cible = 0;
            Demarrer();
        }

        bool flashAlerte;
        public void Flash(string t, bool alerte = false)
        {
            flash = t; flashAlerte = alerte;
            flashJusque = DateTime.Now.AddSeconds(alerte ? 6 : 2.2);
            toast.Cible = 1;
            if (!Visible && alerte) Montrer();
            Demarrer();
        }

        public void Afficher(EtatTrade e) { etat = e; Rafraichir(); }

        public void Rafraichir()
        {
            var r = Appli.Reg;
            message = Appli.Cat == null ? "Téléchargement des values…" :
                !Appli.Det.Pret ? "Préparation de la détection…" :
                r.ZoneDonne == null || r.ZoneRecoit == null ? "Calibre les zones · Ctrl+Maj+K" :
                Appli.EnPause ? "En pause · Ctrl+Maj+P" :
                etat != null && !etat.Reconnu ? "Écran de trade non détecté" : "En attente d'un trade";
            enTrade = !Appli.EnPause && etat != null && etat.Reconnu && etat.Toutes.Any(c => !c.Vide);
            if (enTrade)
            {
                var b = Appli.BilanDe(etat);
                ecart.Cible = b.Ecart; donne.Cible = b.Donne; recoit.Cible = b.Recoit;
                double tot = b.Donne + b.Recoit;
                ratio.Cible = tot > 0 ? b.Recoit / tot : 0.5;
                couleurCible = Theme.VerdictCouleur(b.Verdict(r.SeuilEquitable));
            }
            mode.Cible = enTrade ? 1 : 0;
            Cibles();
            Demarrer();
        }

        int Lignes()
        {
            if (!enTrade) return 0;
            return Math.Min(8, Math.Max(etat.Donne.Count(c => !c.Vide), etat.Recoit.Count(c => !c.Vide)));
        }

        void Cibles()
        {
            float e = survol ? 1 : 0;
            etendu.Cible = e;
            if (enTrade)
            {
                w.Cible = Theme.D(760);
                h.Cible = Theme.D(86) + e * (Theme.D(14) + Lignes() * Theme.D(34) + Theme.D(52));
            }
            else
            {
                w.Cible = Theme.D(survol ? 340 : 300);
                h.Cible = Theme.D(40) + e * Theme.D(56);
            }
        }

        void Demarrer()
        {
            if (!Visible && !masquage) return;
            dernier = chrono.Elapsed.TotalSeconds;
            if (!horloge.Enabled) horloge.Start();
        }

        // ---------- boucle d'animation ----------

        void Image_()
        {
            double t = chrono.Elapsed.TotalSeconds;
            float dt = (float)Math.Min(0.05, t - dernier);
            dernier = t;
            pulsation = (float)t;

            // survol : on suit la souris même quand elle sort (les fenêtres en couche ne le signalent pas toujours)
            bool dedans = place.Contains(Cursor.Position) && Corps().Contains(new PointF(Cursor.Position.X - place.X, Cursor.Position.Y - place.Y));
            if (dedans != survol && !glisse) { survol = dedans; Cibles(); }
            if (flash != null && DateTime.Now > flashJusque) toast.Cible = 0;

            w.Pas(dt); h.Pas(dt); etendu.Pas(dt, 260); opacite.Pas(dt, 160); toast.Pas(dt, 240);
            ecart.Pas(dt); donne.Pas(dt); recoit.Pas(dt); ratio.Pas(dt, 6); mode.Pas(dt, 10);
            couleur = Couche.Melange(couleur, couleurCible, 1 - (float)Math.Exp(-8 * dt));
            foreach (var k in apparition.Keys.ToList()) apparition[k] = Math.Min(1, apparition[k] + dt * 4.5f);

            Dessiner();

            if (masquage && opacite.X <= 0.01f) { masquage = false; Hide(); horloge.Stop(); return; }
            bool calme = w.Stable && h.Stable && etendu.Stable && opacite.Stable && toast.Stable && ecart.Stable && donne.Stable && recoit.Stable
                && ratio.Stable && mode.Stable && apparition.Values.All(v => v >= 1) && couleur.ToArgb() == couleurCible.ToArgb();
            // au repos : la pastille continue de pulser doucement, à cadence réduite
            horloge.Interval = calme ? 50 : 15;
        }

        RectangleF Corps() { return new RectangleF(Marge, Marge, w.X, h.X); }

        Screen EcranJeu()
        {
            var z = Appli.Reg.ZoneDonne;
            return z != null ? Screen.FromRectangle(z.Rect) : Screen.PrimaryScreen;
        }

        void Dessiner()
        {
            if (!IsHandleCreated) return;
            int largeur = (int)Math.Ceiling(w.X) + 2 * Marge, hauteur = (int)Math.Ceiling(h.X) + 2 * Marge + Theme.D(44);
            var ec = EcranJeu().Bounds;
            var d = Appli.Reg.OverlayPos;
            int x = ec.X + ec.Width / 2 - largeur / 2 + d.X;
            int y = ec.Y + Theme.D(10) - Marge + d.Y;
            place = new Rectangle(x, y, largeur, hauteur);
            using (var b = Rendre(largeur, hauteur)) Couche.Appliquer(Handle, b, place.Location);
        }

        // Rendu complet d'une image (sert aussi à --render)
        public Bitmap Rendre(int largeur, int hauteur)
        {
            var b = new Bitmap(largeur, hauteur, PixelFormat.Format32bppArgb);
            zones.Clear();
            using (var g = Graphics.FromImage(b))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(Color.Transparent);
                float op = Math.Max(0, Math.Min(1, opacite.X));
                if (op <= 0.005f) return b;
                var corps = Corps();
                float rayon = Math.Min(Theme.D(20), corps.Height / 2);

                // descente à l'apparition
                g.TranslateTransform(0, (1 - op) * -Theme.D(14));
                Couche.Ombre(g, corps, rayon, op, Theme.D(16));
                Theme.Remplir(g, Color.FromArgb((int)(236 * op), 16, 17, 20), corps, rayon);
                Theme.Contour(g, Color.FromArgb((int)(34 * op), 255, 255, 255), corps, rayon);

                float m = (float)mode.X;
                // le contenu reste à l'intérieur du bandeau ; celui du trade n'apparaît qu'une fois la barre assez ouverte
                var avant = g.Save();
                using (var forme = Theme.Arrondi(corps, rayon)) g.SetClip(forme, CombineMode.Intersect);
                float ouverture = Math.Max(0, Math.Min(1, (w.X - Theme.D(420)) / (float)Theme.D(300)));
                if (m < 0.999f) DessinerAttente(g, corps, op * (1 - m) * (1 - ouverture * m));
                if (m > 0.001f && ouverture > 0.01f) DessinerTrade(g, corps, op * m * ouverture * ouverture);
                g.Restore(avant);

                // toast
                if (toast.X > 0.01f && flash != null)
                {
                    float tw = Couche.Largeur(g, flash, Theme.Gras(9f)) + Theme.D(36);
                    var tr = new RectangleF(corps.X + corps.Width / 2 - tw / 2, corps.Bottom + Theme.D(8) - (1 - toast.X) * Theme.D(10), tw, Theme.D(28));
                    float ta = op * Math.Min(1, toast.X);
                    Theme.Remplir(g, Couche.Alpha(flashAlerte ? Theme.Ambre : Theme.Accent, ta), tr, tr.Height / 2);
                    Couche.Texte(g, flash, Theme.Gras(9f), Couche.Alpha(flashAlerte ? Color.FromArgb(40, 26, 0) : Color.White, ta), tr.X + tr.Width / 2, tr.Y + Theme.D(6), 1);
                }
            }
            return b;
        }

        void Point_(Graphics g, Color c, float cx, float cy, float r, float a)
        {
            float p = 0.5f + 0.5f * (float)Math.Sin(pulsation * 3.2);
            using (var br = new SolidBrush(Couche.Alpha(c, a * 0.25f * (1 - p))))
                g.FillEllipse(br, cx - r - p * r * 1.6f, cy - r - p * r * 1.6f, 2 * (r + p * r * 1.6f), 2 * (r + p * r * 1.6f));
            using (var br = new SolidBrush(Couche.Alpha(c, a))) g.FillEllipse(br, cx - r, cy - r, 2 * r, 2 * r);
        }

        void DessinerAttente(Graphics g, RectangleF c, float a)
        {
            bool ok = message == "En attente d'un trade";
            var col = ok ? Theme.Vert : Appli.EnPause ? Theme.Doux : Theme.Ambre;
            float cy = c.Y + Theme.D(20);
            Point_(g, col, c.X + Theme.D(22), cy, Theme.D(4), a);
            Couche.Texte(g, message, Theme.Gras(9.5f), Couche.Alpha(Theme.Texte, a), c.X + Theme.D(36), cy - Theme.D(9));
            Couche.Texte(g, "BGSI", Theme.Chiffre(8.5f), Couche.Alpha(Theme.Pale, a), c.Right - Theme.D(16), cy - Theme.D(8), 2);
            if (etendu.X > 0.05f) Boutons(g, c, a * Math.Min(1, (float)etendu.X), c.Y + Theme.D(48));
        }

        void DessinerTrade(Graphics g, RectangleF c, float a)
        {
            float haut = Theme.D(86);
            float xg = c.X + Theme.D(18), xd = c.Right - Theme.D(18);
            // --- côté gauche : je donne
            float yIc = c.Y + Theme.D(18);
            var b = Appli.BilanDe(etat);
            float xIc = Icones(g, etat.Donne, xg, yIc, a, false);
            Couche.Texte(g, "TU DONNES", Theme.Gras(7.5f), Couche.Alpha(Theme.Pale, a), xIc + Theme.D(10), c.Y + Theme.D(14));
            Couche.Texte(g, Fmt.Court(donne.X), Theme.Chiffre(16f), Couche.Alpha(Theme.Texte, a), xIc + Theme.D(9), c.Y + Theme.D(27));
            Demande(g, b.DemandeDonne, b.NbDonne > 0, xIc + Theme.D(10), c.Y + Theme.D(56), a, false);
            // --- côté droit : je reçois
            float xIcD = Icones(g, etat.Recoit, xd, yIc, a, true);
            Couche.Texte(g, "TU REÇOIS", Theme.Gras(7.5f), Couche.Alpha(Theme.Pale, a), xIcD - Theme.D(10), c.Y + Theme.D(14), 2);
            Couche.Texte(g, Fmt.Court(recoit.X), Theme.Chiffre(16f), Couche.Alpha(Theme.Texte, a), xIcD - Theme.D(9), c.Y + Theme.D(27), 2);
            Demande(g, b.DemandeRecoit, b.NbRecoit > 0, xIcD - Theme.D(10), c.Y + Theme.D(56), a, true);
            // --- centre : écart + verdict
            float cx = c.X + c.Width / 2;
            int v = b.Verdict(Appli.Reg.SeuilEquitable);
            Couche.Texte(g, Fmt.Signe(ecart.X), Theme.Chiffre(19f), Couche.Alpha(couleur, a), cx, c.Y + Theme.D(10), 1);
            string chip = Bilan.TexteVerdict(v) + "  ·  " + Fmt.Pct(b.Pourcent);
            float cw = Couche.Largeur(g, chip, Theme.Gras(8.5f)) + Theme.D(22);
            var cr = new RectangleF(cx - cw / 2, c.Y + Theme.D(48), cw, Theme.D(22));
            Theme.Remplir(g, Couche.Alpha(couleur, a * 0.16f), cr, cr.Height / 2);
            Couche.Texte(g, chip, Theme.Gras(8.5f), Couche.Alpha(couleur, a), cx, cr.Y + Theme.D(4), 1);
            int douteux = etat.Toutes.Count(x => x.Douteux(Appli.Reg.SeuilConfiance));
            if (douteux > 0)
            {
                Point_(g, Theme.Ambre, cr.Right + Theme.D(10), cr.Y + cr.Height / 2, Theme.D(3), a);
            }
            // --- jauge d'équilibre en bas du bandeau
            var jr = new RectangleF(c.X + Theme.D(18), c.Y + haut - Theme.D(9), c.Width - Theme.D(36), Theme.D(3));
            Theme.Remplir(g, Color.FromArgb((int)(40 * a), 255, 255, 255), jr, 1.5f);
            float milieu = jr.X + jr.Width * 0.5f, pos = jr.X + jr.Width * (float)ratio.X;
            var seg = RectangleF.FromLTRB(Math.Min(milieu, pos), jr.Y, Math.Max(milieu, pos), jr.Bottom);
            if (seg.Width > 0.5f) Theme.Remplir(g, Couche.Alpha(couleur, a), seg, 1.5f);
            using (var br = new SolidBrush(Couche.Alpha(Color.White, a))) g.FillEllipse(br, pos - Theme.D(4), jr.Y + jr.Height / 2 - Theme.D(4), Theme.D(8), Theme.D(8));

            // --- détail au survol
            float e = (float)etendu.X;
            if (e > 0.02f)
            {
                float ae = a * Math.Min(1, e * 1.4f);
                float y0 = c.Y + haut + Theme.D(4);
                using (var p = new Pen(Color.FromArgb((int)(26 * ae), 255, 255, 255))) g.DrawLine(p, c.X + Theme.D(18), y0, c.Right - Theme.D(18), y0);
                float colW = (c.Width - Theme.D(54)) / 2;
                var st = g.Save();
                g.SetClip(new RectangleF(c.X, y0, c.Width, Math.Max(0, c.Bottom - y0)), CombineMode.Intersect);
                Liste(g, etat.Donne, c.X + Theme.D(18), y0 + Theme.D(10), colW, ae);
                Liste(g, etat.Recoit, c.X + Theme.D(36) + colW, y0 + Theme.D(10), colW, ae);
                Boutons(g, c, ae, c.Bottom - Theme.D(46));
                g.Restore(st);
            }
        }

        public static Color CouleurDemande(double d)
        {
            return d >= 4 ? Color.FromArgb(84, 204, 114) : d >= 3 ? Color.FromArgb(166, 216, 106) : d >= 2.5 ? Color.FromArgb(244, 225, 124)
                : d >= 1.5 ? Color.FromArgb(255, 202, 115) : d > 0 ? Color.FromArgb(242, 120, 130) : Theme.Pale;
        }

        // Petite jauge de demande (5 segments) + note, ancrée à gauche ou à droite
        static void Demande(Graphics g, double d, bool montrer, float x, float y, float a, bool versGauche)
        {
            if (!montrer) return;
            float seg = Theme.D(9), ec = Theme.D(2), hh = Theme.D(4);
            string t = Fmt.Demande(d) + "/5";
            float tw = Couche.Largeur(g, t, Theme.Gras(7.5f));
            float total = 5 * seg + 4 * ec + Theme.D(6) + tw;
            float x0 = versGauche ? x - total : x;
            var col = CouleurDemande(d);
            for (int i = 0; i < 5; i++)
            {
                var r = new RectangleF(x0 + i * (seg + ec), y + Theme.D(4), seg, hh);
                Theme.Remplir(g, Color.FromArgb((int)(40 * a), 255, 255, 255), r, hh / 2);
                float k = (float)Math.Max(0, Math.Min(1, d - i));
                if (k > 0) Theme.Remplir(g, Couche.Alpha(col, a), new RectangleF(r.X, r.Y, r.Width * k, r.Height), hh / 2);
            }
            Couche.Texte(g, t, Theme.Gras(7.5f), Couche.Alpha(col, a), x0 + 5 * (seg + ec) + Theme.D(4), y);
        }

        // Pile d'icônes qui se chevauchent ; renvoie l'abscisse où commence (ou finit) le texte.
        float Icones(Graphics g, List<ResultatCase> cases, float x, float y, float a, bool versGauche)
        {
            var l = cases.Where(c => !c.Vide).ToList();
            int n = Math.Min(5, l.Count);
            float t = Theme.D(40), pas = Theme.D(30);
            float total = n == 0 ? 0 : t + (n - 1) * pas;
            float depart = versGauche ? x - total : x;
            for (int i = n - 1; i >= 0; i--)
            {
                var c = l[i];
                float ap;
                if (!apparition.TryGetValue(c.Id, out ap)) { apparition[c.Id] = ap = 0; }
                float k = Facile(ap);                       // échelle : dépasse légèrement 1 (effet « pop »)
                float ka = Math.Max(0, Math.Min(1, ap * 1.8f)); // opacité : bornée
                float s = t * (0.6f + 0.4f * k);
                float ix = depart + i * pas + (t - s) / 2, iy = y + (t - s) / 2 + (1 - Math.Min(1, k)) * Theme.D(6);
                var r = new RectangleF(ix, iy, s, s);
                Theme.Remplir(g, Color.FromArgb((int)(255 * a * ka), 16, 17, 20), RectangleF.Inflate(r, Theme.D(2), Theme.D(2)), Theme.D(11));
                Vignette(g, c, r, a * ka);
                if (c.Douteux(Appli.Reg.SeuilConfiance)) Point_(g, Theme.Ambre, r.Right - Theme.D(3), r.Y + Theme.D(3), Theme.D(3.5), a * ka);
            }
            if (l.Count > 5)
            {
                string plus = "+" + (l.Count - 5);
                Couche.Texte(g, plus, Theme.Gras(8f), Couche.Alpha(Theme.Doux, a), versGauche ? depart - Theme.D(6) : depart + total + Theme.D(6), y + t / 2 - Theme.D(7), versGauche ? 2 : 0);
                total += Theme.D(22);
            }
            return versGauche ? x - total : x + total;
        }

        static float Facile(float t) { t = Math.Max(0, Math.Min(1, t)); float s = 1.70158f; t -= 1; return t * t * ((s + 1) * t + s) + 1; } // léger dépassement

        void Vignette(Graphics g, ResultatCase c, RectangleF r, float a)
        {
            var bm = Vignettes.Get(Vignettes.AssetDe(Appli.Cat, c.Nom, c.Variante), Theme.D(40));
            using (var p = Theme.Arrondi(r, Theme.D(9)))
            {
                if (bm != null)
                {
                    var st = g.Save();
                    g.SetClip(p, CombineMode.Intersect);
                    var cm = new ColorMatrix { Matrix33 = a };
                    using (var ia = new ImageAttributes())
                    {
                        ia.SetColorMatrix(cm);
                        g.DrawImage(bm, Rectangle.Round(r), 0, 0, bm.Width, bm.Height, GraphicsUnit.Pixel, ia);
                    }
                    g.Restore(st);
                }
                else
                {
                    using (var b = new SolidBrush(Color.FromArgb((int)(255 * a), 40, 40, 44))) g.FillPath(b, p);
                    Couche.Texte(g, "?", Theme.Gras(10f), Couche.Alpha(Theme.Ambre, a), r.X + r.Width / 2, r.Y + r.Height / 2 - Theme.D(9), 1);
                }
            }
        }

        void Liste(Graphics g, List<ResultatCase> cases, float x, float y, float largeur, float a)
        {
            var l = cases.Where(c => !c.Vide).Take(8).ToList();
            if (l.Count == 0) { Couche.Texte(g, "Aucun pet", Theme.P(9f), Couche.Alpha(Theme.Pale, a), x, y + Theme.D(6)); return; }
            for (int i = 0; i < l.Count; i++)
            {
                var c = l[i];
                var r = new RectangleF(x - Theme.D(6), y + i * Theme.D(34), largeur + Theme.D(12), Theme.D(32));
                zones.Add(new KeyValuePair<RectangleF, string>(r, "case:" + c.Id));
                if (r.Contains(posSouris)) Theme.Remplir(g, Color.FromArgb((int)(18 * a), 255, 255, 255), r, Theme.D(8));
                Vignette(g, c, new RectangleF(x, r.Y + Theme.D(3), Theme.D(26), Theme.D(26)), a);
                bool d = c.Douteux(Appli.Reg.SeuilConfiance);
                int q; if (!Appli.Quantites.TryGetValue(c.Empreinte, out q)) q = 1;
                string nom = c.Nom == null ? "Inconnu · clique pour corriger" : (q > 1 ? q + "× " : "") + c.Nom;
                var en = c.Nom == null ? null : Appli.Cat.Trouver(c.Nom, c.Variante);
                string val = en == null || en.Valeur <= 0 ? "?" : Fmt.Court(en.Valeur * q);
                float vw = Couche.Largeur(g, val, Theme.Gras(9.5f));
                var st = g.Save();
                g.SetClip(new RectangleF(x + Theme.D(34), r.Y, largeur - Theme.D(44) - vw, r.Height), CombineMode.Intersect);
                Couche.Texte(g, nom, Theme.Gras(9f), Couche.Alpha(c.Nom == null ? Theme.Ambre : Theme.Texte, a), x + Theme.D(34), r.Y + Theme.D(2));
                string sous = c.Nom == null ? "" : Variantes.Nom(c.Variante) + (d ? "  ·  à vérifier" : "");
                Couche.Texte(g, sous, Theme.P(7.5f), Couche.Alpha(d ? Theme.Ambre : Theme.Variante(c.Variante), a), x + Theme.D(34), r.Y + Theme.D(17));
                if (en != null && en.V.Demande > 0)
                {
                    float sx = x + Theme.D(34) + Couche.Largeur(g, sous, Theme.P(7.5f)) + Theme.D(6);
                    Couche.Texte(g, "·  demande " + Fmt.Demande(en.V.Demande), Theme.P(7.5f), Couche.Alpha(CouleurDemande(en.V.Demande), a), sx, r.Y + Theme.D(17));
                }
                g.Restore(st);
                Couche.Texte(g, val, Theme.Gras(9.5f), Couche.Alpha(d ? Theme.Ambre : Theme.Texte, a), x + largeur, r.Y + Theme.D(8), 2);
            }
        }

        void Boutons(Graphics g, RectangleF c, float a, float y)
        {
            var items = new[]
            {
                new KeyValuePair<string, string>("pause", Appli.EnPause ? Theme.GLecture : Theme.GPause),
                new KeyValuePair<string, string>("calibrer", Theme.GCible),
                new KeyValuePair<string, string>("sauver", Theme.GSauver),
                new KeyValuePair<string, string>("app", Theme.GApp),
                new KeyValuePair<string, string>("fermer", Theme.GFermer)
            };
            string[] noms = { Appli.EnPause ? "Reprendre" : "Pause", "Calibrer", "Enregistrer", "Ouvrir l'app", "Fermer" };
            float bw = Theme.D(enTrade ? 112 : 58), ec = Theme.D(6);
            float total = items.Length * bw + (items.Length - 1) * ec;
            float x = c.X + c.Width / 2 - total / 2;
            for (int i = 0; i < items.Length; i++)
            {
                var r = new RectangleF(x + i * (bw + ec), y, bw, Theme.D(32));
                zones.Add(new KeyValuePair<RectangleF, string>(r, items[i].Key));
                bool s = r.Contains(posSouris);
                Theme.Remplir(g, Color.FromArgb((int)((s ? 30 : 14) * a), 255, 255, 255), r, Theme.D(9));
                var col = Couche.Alpha(items[i].Key == "fermer" && s ? Theme.Rouge : Theme.Texte, a * (s ? 1 : 0.8f));
                if (enTrade)
                {
                    Couche.Texte(g, items[i].Value, Theme.Ic(9.5f), col, r.X + Theme.D(14), r.Y + Theme.D(9));
                    Couche.Texte(g, noms[i], Theme.P(8.5f), col, r.X + Theme.D(34), r.Y + Theme.D(8));
                }
                else Couche.Texte(g, items[i].Value, Theme.Ic(10f), col, r.X + r.Width / 2, r.Y + Theme.D(9), 1);
            }
        }

        // ---------- souris ----------

        PointF Local(Point ecran) { return new PointF(ecran.X - place.X, ecran.Y - place.Y); }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            posSouris = e.Location;
            if (appui && !glisse && (Math.Abs(Cursor.Position.X - origineGlisse.X) > 4 || Math.Abs(Cursor.Position.Y - origineGlisse.Y) > 4)) glisse = true;
            if (glisse)
            {
                Appli.Reg.OverlayPos = new Point(decalageGlisse.X + Cursor.Position.X - origineGlisse.X, decalageGlisse.Y + Cursor.Position.Y - origineGlisse.Y);
            }
            Cursor = zones.Any(z => z.Key.Contains(e.Location)) ? Cursors.Hand : Cursors.Default;
            Demarrer();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            appui = true; glisse = false;
            origineGlisse = Cursor.Position;
            decalageGlisse = Appli.Reg.OverlayPos;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (!appui) return;
            appui = false;
            if (glisse) { glisse = false; if (!Appli.Test) Stockage.SauverReglages(Appli.Reg); return; }
            var z = zones.FirstOrDefault(k => k.Key.Contains(e.Location));
            if (z.Value == null) return;
            switch (z.Value)
            {
                case "pause": Appli.Pause(!Appli.EnPause); break;
                case "calibrer": Appli.Calibrer(false); break;
                case "sauver": Appli.EnregistrerTradeEnCours(); break;
                case "app": Appli.OuvrirApp("overlay"); break;
                case "fermer": Appli.BasculerOverlay(); break;
                default:
                    if (z.Value.StartsWith("case:")) Appli.DemanderCorrection(z.Value.Substring(5));
                    break;
            }
        }

        // Pour --render : saute toutes les animations à leur état final
        public void Finir(bool avecSurvol)
        {
            survol = avecSurvol;
            Cibles();
            foreach (var r in new[] { w, h, etendu, opacite, toast }) r.Finir();
            foreach (var l in new[] { ecart, donne, recoit, ratio, mode }) l.X = l.Cible;
            couleur = couleurCible;
            foreach (var k in apparition.Keys.ToList()) apparition[k] = 1;
        }

        public Bitmap Image(float temps)
        {
            // avance la simulation de « temps » secondes (pas de 1/60 s) puis rend l'image
            float t = 0;
            while (t < temps)
            {
                float dt = 1 / 60f; t += dt; pulsation += dt;
                w.Pas(dt); h.Pas(dt); etendu.Pas(dt, 260); opacite.Pas(dt, 160); toast.Pas(dt, 240);
                ecart.Pas(dt); donne.Pas(dt); recoit.Pas(dt); ratio.Pas(dt, 6); mode.Pas(dt, 10);
                couleur = Couche.Melange(couleur, couleurCible, 1 - (float)Math.Exp(-8 * dt));
                foreach (var k in apparition.Keys.ToList()) apparition[k] = Math.Min(1, apparition[k] + dt * 4.5f);
            }
            return Rendre((int)Math.Ceiling(w.X) + 2 * Marge, (int)Math.Ceiling(h.X) + 2 * Marge + Theme.D(44));
        }

        public void PreparerRendu(bool visible) { opacite.Cible = visible ? 1 : 0; }
    }

    // Étiquettes posées sur les cases, transparentes aux clics, avec fondu quand la valeur change.
    class Marqueurs : Form
    {
        EtatTrade etat;
        readonly Dictionary<string, float> fondu = new Dictionary<string, float>();
        readonly Timer horloge = new Timer { Interval = 16 };
        Rectangle place;
        public Point? Origine; // --render : position fictive

        public Marqueurs()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            Text = "Bulle — étiquettes";
            horloge.Tick += (s, e) => Avancer(0.016f);
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= Couche.WS_EX_LAYERED | Couche.WS_EX_TOOLWINDOW | Couche.WS_EX_TOPMOST | Couche.WS_EX_TRANSPARENT | Couche.WS_EX_NOACTIVATE;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Couche.ExclureDesCaptures(Handle); }

        public void Effacer() { etat = null; fondu.Clear(); horloge.Stop(); if (Visible) Hide(); }

        public void Afficher(EtatTrade e)
        {
            var r = Appli.Reg;
            if (!r.Marqueurs || !Appli.OverlayVisible || r.ZoneDonne == null || r.ZoneRecoit == null || !e.Reconnu) { Effacer(); return; }
            etat = e;
            place = Rectangle.Union(r.ZoneDonne.Rect, r.ZoneRecoit.Rect);
            place.Inflate(Theme.D(6), Theme.D(6));
            if (!Visible) Show();
            horloge.Start();
            Avancer(0);
        }

        static string Cle(ResultatCase c) { return c.Case.X + ":" + c.Case.Y + ":" + c.Nom + ":" + c.Variante; }

        void Avancer(float dt)
        {
            if (etat == null) { horloge.Stop(); return; }
            bool fini = true;
            foreach (var c in etat.Toutes)
            {
                string k = Cle(c);
                float v; fondu.TryGetValue(k, out v);
                v = Math.Min(1, v + dt * 6);
                fondu[k] = v;
                if (v < 1) fini = false;
            }
            if (IsHandleCreated && place.Width > 0)
                using (var b = Rendre()) Couche.Appliquer(Handle, b, place.Location);
            if (fini) horloge.Stop();
        }

        public Bitmap Rendre()
        {
            var b = new Bitmap(Math.Max(1, place.Width), Math.Max(1, place.Height), PixelFormat.Format32bppArgb);
            if (etat == null) return b;
            var o = Origine ?? place.Location;
            using (var g = Graphics.FromImage(b))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.Clear(Color.Transparent);
                foreach (var c in etat.Toutes)
                {
                    if (c.Vide) continue;
                    float a; fondu.TryGetValue(Cle(c), out a);
                    var r = new RectangleF(c.Case.X - o.X + 2, c.Case.Y - o.Y + 2, c.Case.Width - 4, c.Case.Height - 4);
                    bool d = c.Douteux(Appli.Reg.SeuilConfiance);
                    var col = d ? Theme.Ambre : Theme.Vert;
                    Theme.Contour(g, Couche.Alpha(col, 0.75f * a), r, Theme.D(8), 1.6f);
                    int q; if (!Appli.Quantites.TryGetValue(c.Empreinte, out q)) q = 1;
                    var en = c.Nom == null ? null : Appli.Cat.Trouver(c.Nom, c.Variante);
                    string t = c.Nom == null ? "?" : en == null || en.Valeur <= 0 ? "?" : Fmt.Court(en.Valeur * q);
                    var f = Theme.Chiffre(8.5f);
                    float tw = Couche.Largeur(g, t, f) + Theme.D(20);
                    var pr = new RectangleF(r.X + r.Width / 2 - tw / 2, r.Bottom - Theme.D(24) + (1 - a) * Theme.D(5), tw, Theme.D(20));
                    Theme.Remplir(g, Color.FromArgb((int)(225 * a), 14, 15, 18), pr, pr.Height / 2);
                    using (var br = new SolidBrush(Couche.Alpha(col, a))) g.FillEllipse(br, pr.X + Theme.D(7), pr.Y + pr.Height / 2 - Theme.D(2.5), Theme.D(5), Theme.D(5));
                    Couche.Texte(g, t, f, Couche.Alpha(d ? Theme.Ambre : Color.White, a), pr.X + Theme.D(15), pr.Y + Theme.D(3.5));
                }
            }
            return b;
        }

        // --render
        public void Preparer(EtatTrade e, Rectangle zone) { etat = e; place = zone; foreach (var c in e.Toutes) fondu[Cle(c)] = 1; }
    }
}
