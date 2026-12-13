// Installeur / désinstalleur de Bulle : un seul exe autonome qui embarque l'application (ressource charge.zip).
// Installation par utilisateur (pas de droits administrateur) dans %LOCALAPPDATA%\Programs\Bulle.
//
// Options : --desinstaller   --silencieux   --dossier <chemin>   --test (aucun raccourci, aucune clé de registre)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Installation de Bulle")]
[assembly: AssemblyProduct("Bulle")]
[assembly: AssemblyVersion("1.2.0.0")]
[assembly: AssemblyFileVersion("1.2.0.0")]

namespace BgsiInstalleur
{
    class Options
    {
        public string Dossier;
        public bool Bureau = true, Demarrage = false, Lancer = true, GarderDonnees = true, Test, Silencieux;
    }

    // ------------------------------------------------------------------ le travail
    static class Moteur
    {
        public const string Nom = "Bulle", Version = "1.2.0", Exe = "Bulle.exe", Desinstalleur = "Desinstaller.exe";
        const string CleDesinstall = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Bulle";
        const string CleRun = @"Software\Microsoft\Windows\CurrentVersion\Run";

        public static string DossierParDefaut
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", Nom); }
        }

        public static string DossierInstalle()
        {
            try { using (var k = Registry.CurrentUser.OpenSubKey(CleDesinstall)) return k == null ? null : k.GetValue("InstallLocation") as string; }
            catch { return null; }
        }

        // L'application s'appelait « BGSI Desk » avant la 1.1 : on récupère ses données puis on la retire.
        static void ReprendreAncienne(string d, Action<double, string> prog)
        {
            const string cle = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\BGSI" + "Desk", ancienNom = "BGSI" + " Desk";
            string ancien = null;
            try { using (var k = Registry.CurrentUser.OpenSubKey(cle)) ancien = k == null ? null : k.GetValue("InstallLocation") as string; } catch { }
            if (ancien == null || !Directory.Exists(ancien) || string.Equals(Path.GetFullPath(ancien).TrimEnd('\\'), Path.GetFullPath(d).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return;
            prog(0.05, "Reprise des données de " + ancienNom + "…");
            foreach (var p in Process.GetProcessesByName("BGSI" + "-Desk")) try { p.Kill(); p.WaitForExit(4000); } catch { }
            string ad = Path.Combine(ancien, "data"), nd = Path.Combine(d, "data");
            try
            {
                if (Directory.Exists(ad) && !Directory.Exists(nd))
                {
                    if (Path.GetPathRoot(ad) == Path.GetPathRoot(nd)) Directory.Move(ad, nd);
                    else Copier(ad, nd);
                }
            }
            catch { }
            foreach (var f in new[] { "BGSI" + "-Desk.exe", "Desinstaller.exe", "LISEZMOI.md" }) try { File.Delete(Path.Combine(ancien, f)); } catch { }
            try { Directory.Delete(Path.Combine(ancien, "web"), true); } catch { }
            try { if (!Directory.EnumerateFileSystemEntries(ancien).Any()) Directory.Delete(ancien); } catch { }
            foreach (var dossier in new[] { Environment.GetFolderPath(Environment.SpecialFolder.Programs), Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory) })
                try { var l = Path.Combine(dossier, ancienNom + ".lnk"); if (File.Exists(l)) File.Delete(l); } catch { }
            try { Registry.CurrentUser.DeleteSubKeyTree(cle, false); } catch { }
            try { using (var k = Registry.CurrentUser.OpenSubKey(CleRun, true)) if (k != null && k.GetValue(ancienNom) != null) k.DeleteValue(ancienNom); } catch { }
        }

        static void Copier(string src, string dst)
        {
            Directory.CreateDirectory(dst);
            foreach (var f in Directory.GetFiles(src)) File.Copy(f, Path.Combine(dst, Path.GetFileName(f)), true);
            foreach (var s in Directory.GetDirectories(src)) Copier(s, Path.Combine(dst, Path.GetFileName(s)));
        }

        static void ArreterAppli(string dossier)
        {
            foreach (var p in Process.GetProcessesByName("Bulle"))
            {
                try
                {
                    string chemin = null;
                    try { chemin = p.MainModule.FileName; } catch { }
                    if (chemin == null || chemin.StartsWith(dossier, StringComparison.OrdinalIgnoreCase)) { p.Kill(); p.WaitForExit(4000); }
                }
                catch { }
            }
        }

        static void Raccourci(string lien, string cible, string dossier)
        {
            var t = Type.GetTypeFromProgID("WScript.Shell");
            dynamic sh = Activator.CreateInstance(t);
            dynamic r = sh.CreateShortcut(lien);
            r.TargetPath = cible;
            r.WorkingDirectory = dossier;
            r.IconLocation = cible + ",0";
            r.Description = "Values, inventaire et overlay de trade pour Bubble Gum Simulator Infinity";
            r.Save();
            Marshal.FinalReleaseComObject(r);
            Marshal.FinalReleaseComObject(sh);
        }

        static string LienMenu { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), Nom + ".lnk"); } }
        static string LienBureau { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Nom + ".lnk"); } }

        static long Taille(string d)
        {
            try { return new DirectoryInfo(d).EnumerateFiles("*", SearchOption.AllDirectories).Where(f => !f.FullName.Contains("\\data\\")).Sum(f => f.Length); }
            catch { return 0; }
        }

        public static void Installer(Options o, Action<double, string> prog)
        {
            string d = o.Dossier;
            prog(0.03, "Préparation…");
            ArreterAppli(d);
            Directory.CreateDirectory(d);
            if (!o.Test) ReprendreAncienne(d, prog);

            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("charge.zip"))
            using (var zip = new ZipArchive(s, ZipArchiveMode.Read))
            {
                var fichiers = zip.Entries.Where(e => e.Name.Length > 0).ToList();
                // l'ancienne interface web est remplacée en entier ; les données (dossier data) ne sont jamais touchées
                string web = Path.Combine(d, "web");
                if (Directory.Exists(web)) Directory.Delete(web, true);
                for (int i = 0; i < fichiers.Count; i++)
                {
                    var e = fichiers[i];
                    string cible = Path.GetFullPath(Path.Combine(d, e.FullName.Replace('/', '\\')));
                    if (!cible.StartsWith(Path.GetFullPath(d), StringComparison.OrdinalIgnoreCase)) continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(cible));
                    for (int essai = 0; ; essai++)
                    {
                        try { e.ExtractToFile(cible, true); break; }
                        catch (IOException) { if (essai > 10) throw; Thread.Sleep(300); }
                    }
                    prog(0.08 + 0.72 * (i + 1) / fichiers.Count, "Copie de " + e.FullName);
                    Thread.Sleep(12);
                }
            }

            string exe = Path.Combine(d, Exe);
            prog(0.84, "Installation du désinstalleur…");
            File.Copy(Application.ExecutablePath, Path.Combine(d, Desinstalleur), true);

            if (!o.Test)
            {
                prog(0.9, "Création des raccourcis…");
                Raccourci(LienMenu, exe, d);
                if (o.Bureau) Raccourci(LienBureau, exe, d);
                else if (File.Exists(LienBureau)) File.Delete(LienBureau);

                prog(0.95, "Enregistrement dans Windows…");
                using (var k = Registry.CurrentUser.CreateSubKey(CleDesinstall))
                {
                    k.SetValue("DisplayName", Nom);
                    k.SetValue("DisplayVersion", Version);
                    k.SetValue("Publisher", Nom);
                    k.SetValue("DisplayIcon", exe + ",0");
                    k.SetValue("InstallLocation", d);
                    k.SetValue("UninstallString", "\"" + Path.Combine(d, Desinstalleur) + "\" --desinstaller");
                    k.SetValue("QuietUninstallString", "\"" + Path.Combine(d, Desinstalleur) + "\" --desinstaller --silencieux");
                    k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                    k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                    k.SetValue("EstimatedSize", (int)(Taille(d) / 1024), RegistryValueKind.DWord);
                    k.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
                }
                using (var k = Registry.CurrentUser.CreateSubKey(CleRun))
                {
                    if (o.Demarrage) k.SetValue(Nom, "\"" + exe + "\" --fond");
                    else if (k.GetValue(Nom) != null) k.DeleteValue(Nom);
                }
            }
            prog(1, "Bulle est installé.");
        }

        public static void Desinstaller(Options o, Action<double, string> prog)
        {
            string d = o.Dossier;
            prog(0.05, "Fermeture de Bulle…");
            ArreterAppli(d);
            if (!o.Test)
            {
                prog(0.2, "Suppression des raccourcis…");
                foreach (var l in new[] { LienMenu, LienBureau }) try { if (File.Exists(l)) File.Delete(l); } catch { }
                prog(0.3, "Nettoyage du registre…");
                try { Registry.CurrentUser.DeleteSubKeyTree(CleDesinstall, false); } catch { }
                try { using (var k = Registry.CurrentUser.OpenSubKey(CleRun, true)) if (k != null && k.GetValue(Nom) != null) k.DeleteValue(Nom); } catch { }
            }
            prog(0.45, "Suppression des fichiers…");
            var aSupprimer = new List<string> { Path.Combine(d, Exe), Path.Combine(d, "web"), Path.Combine(d, "LISEZMOI.md") };
            if (!o.GarderDonnees) aSupprimer.Add(Path.Combine(d, "data"));
            for (int i = 0; i < aSupprimer.Count; i++)
            {
                var p = aSupprimer[i];
                try
                {
                    if (Directory.Exists(p)) Directory.Delete(p, true);
                    else if (File.Exists(p)) File.Delete(p);
                }
                catch { }
                prog(0.45 + 0.45 * (i + 1) / aSupprimer.Count, "Suppression des fichiers…");
                Thread.Sleep(80);
            }
            // le désinstalleur ne peut pas s'effacer lui-même pendant qu'il tourne : cmd s'en charge juste après
            string moi = Application.ExecutablePath;
            string cmd = "/c timeout /t 2 /nobreak >nul & del /f /q \"" + moi + "\"";
            if (!o.GarderDonnees || !Directory.Exists(Path.Combine(d, "data"))) cmd += " & rmdir /q \"" + d + "\"";
            if (moi.StartsWith(d, StringComparison.OrdinalIgnoreCase))
                Process.Start(new ProcessStartInfo("cmd.exe", cmd) { CreateNoWindow = true, UseShellExecute = false, WindowStyle = ProcessWindowStyle.Hidden });
            prog(1, o.GarderDonnees ? "Bulle est désinstallé. Tes données sont conservées." : "Bulle est désinstallé.");
        }
    }

    // ------------------------------------------------------------------ l'interface
    class Fenetre : Form
    {
        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);

        static readonly Color Fond = Color.FromArgb(13, 13, 15), Panneau = Color.FromArgb(22, 22, 25), Bord = Color.FromArgb(40, 40, 46),
            Texte = Color.FromArgb(240, 240, 243), Doux = Color.FromArgb(160, 160, 168), Pale = Color.FromArgb(105, 105, 114),
            Accent = Color.FromArgb(79, 150, 255), Vert = Color.FromArgb(92, 214, 154), Rouge = Color.FromArgb(242, 120, 130);

        readonly bool desinstall;
        readonly Options o;
        string page = "accueil", pagePrec;
        float transition = 1;              // 0 → 1 pendant le changement de page
        double progCible, progAff, coche;  // progression et animation de la coche
        string etape = "", erreur;
        readonly TextBox champ;
        readonly System.Windows.Forms.Timer horloge = new System.Windows.Forms.Timer { Interval = 15 };
        readonly Stopwatch chrono = Stopwatch.StartNew();
        double dernier;
        readonly List<KeyValuePair<RectangleF, string>> zones = new List<KeyValuePair<RectangleF, string>>();
        string survol;
        float echelle;
        Icon icone;
        string familleTitre, familleTexte;

        float D(float v) { return v * echelle; }

        public Fenetre(bool desinstall, Options o)
        {
            this.desinstall = desinstall;
            this.o = o;
            using (var g = CreateGraphics()) echelle = g.DpiX / 96f;
            var noms = new HashSet<string>(new InstalledFontCollection().Families.Select(f => f.Name));
            familleTitre = noms.Contains("Segoe UI Variable Display") ? "Segoe UI Variable Display" : "Segoe UI";
            familleTexte = noms.Contains("Segoe UI Variable Text") ? "Segoe UI Variable Text" : "Segoe UI";
            try { icone = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            Icon = icone;
            Text = desinstall ? "Désinstaller Bulle" : "Installer Bulle";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size((int)D(640), (int)D(440));
            BackColor = Fond;
            DoubleBuffered = true;
            Font = new Font(familleTexte, 9.5f);

            champ = new TextBox { BorderStyle = BorderStyle.None, BackColor = Panneau, ForeColor = Texte, Font = new Font(familleTexte, 10f), Text = o.Dossier };
            champ.SetBounds((int)D(52), (int)D(238), (int)D(420), (int)D(22));
            champ.TextChanged += (s, e) => o.Dossier = champ.Text.Trim();
            Shown += (s, e) => { champ.SelectionStart = champ.Text.Length; champ.SelectionLength = 0; ActiveControl = null; };
            Controls.Add(champ);
            champ.Visible = !desinstall;

            horloge.Tick += (s, e) => Avancer();
            horloge.Start();
        }

        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ClassStyle |= 0x20000; return cp; } // ombre de fenêtre
        }

        void Aller(string p) { pagePrec = page; page = p; transition = 0; champ.Visible = false; }

        void Avancer()
        {
            double t = chrono.Elapsed.TotalSeconds, dt = Math.Min(0.05, t - dernier);
            dernier = t;
            if (transition < 1) { transition = (float)Math.Min(1, transition + dt / 0.38); if (transition >= 1 && page == "accueil" && !desinstall) champ.Visible = true; }
            progAff += (progCible - progAff) * (1 - Math.Exp(-7 * dt));
            if (page == "fini" && transition > 0.6) coche = Math.Min(1, coche + dt / 0.7);
            Invalidate();
        }

        static float Doux_(float t) { return 1 - (float)Math.Pow(1 - t, 3); }

        // ---------- dessin ----------

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Fond);
            zones.Clear();
            using (var p = new Pen(Bord)) g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);

            // en-tête
            if (icone != null) using (var ic = new Icon(icone, (int)D(40), (int)D(40))) g.DrawIcon(ic, new Rectangle((int)D(28), (int)D(26), (int)D(40), (int)D(40)));
            Texte_(g, "Bulle", Titre(15), Texte, D(80), D(26));
            Texte_(g, "Version " + Moteur.Version + "  ·  values & trades pour BGSI", Corps(9), Pale, D(81), D(50));
            Bouton(g, "fermer", new RectangleF(Width - D(48), D(16), D(32), D(32)), "✕", false, true);

            float k = Doux_(transition);
            if (pagePrec != null && transition < 1) DessinerPage(g, pagePrec, 1 - k, -D(40) * k);
            DessinerPage(g, page, k, D(40) * (1 - k));
        }

        Font Titre(float pt) { return new Font(familleTitre, pt, FontStyle.Bold); }
        Font Corps(float pt) { return new Font(familleTexte, pt); }

        void Texte_(Graphics g, string t, Font f, Color c, float x, float y, float largeur = 0)
        {
            using (f) using (var b = new SolidBrush(c))
            {
                if (largeur > 0) g.DrawString(t, f, b, new RectangleF(x, y, largeur, D(200)));
                else g.DrawString(t, f, b, x, y);
            }
        }

        static Color A(Color c, float a) { return Color.FromArgb(Math.Max(0, Math.Min(255, (int)(c.A * a))), c); }

        static GraphicsPath Arrondi(RectangleF r, float rayon)
        {
            var p = new GraphicsPath(); float d = rayon * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure(); return p;
        }

        void Remplir(Graphics g, Color c, RectangleF r, float rayon) { using (var p = Arrondi(r, rayon)) using (var b = new SolidBrush(c)) g.FillPath(b, p); }
        void Contour(Graphics g, Color c, RectangleF r, float rayon) { using (var p = Arrondi(r, rayon)) using (var pen = new Pen(c)) g.DrawPath(pen, p); }

        void Bouton(Graphics g, string id, RectangleF r, string texte, bool primaire, bool discret = false, float a = 1)
        {
            zones.Add(new KeyValuePair<RectangleF, string>(r, id));
            bool s = survol == id;
            if (primaire) Remplir(g, A(s ? Color.FromArgb(106, 167, 255) : Accent, a), r, D(9));
            else if (!discret) { Remplir(g, A(s ? Color.FromArgb(34, 34, 38) : Panneau, a), r, D(9)); Contour(g, A(Bord, a), r, D(9)); }
            else if (s) Remplir(g, A(Color.FromArgb(34, 34, 38), a), r, D(8));
            var col = A(primaire ? Color.White : id == "fermer" && s ? Rouge : Texte, a);
            using (var f = discret ? Corps(10) : Titre(10)) using (var b = new SolidBrush(col))
            {
                var sz = g.MeasureString(texte, f);
                g.DrawString(texte, f, b, r.X + (r.Width - sz.Width) / 2, r.Y + (r.Height - sz.Height) / 2);
            }
        }

        void Case(Graphics g, string id, float x, float y, string texte, string detail, bool valeur, float a)
        {
            var r = new RectangleF(x, y, D(520), D(30));
            zones.Add(new KeyValuePair<RectangleF, string>(r, id));
            var b = new RectangleF(x, y + D(6), D(34), D(18));
            Remplir(g, A(valeur ? Accent : Bord, a), b, D(9));
            using (var br = new SolidBrush(A(Color.White, a))) g.FillEllipse(br, valeur ? b.Right - D(15) : b.X + D(3), b.Y + D(3), D(12), D(12));
            Texte_(g, texte, Corps(10), A(Texte, a), x + D(46), y + D(5));
            if (detail != null) Texte_(g, detail, Corps(8.5f), A(Pale, a), x + D(46) + g.MeasureString(texte, Corps(10)).Width + D(4), y + D(7));
        }

        void DessinerPage(Graphics g, string p, float a, float dx)
        {
            if (a <= 0.01f) return;
            var etat = g.Save();
            g.TranslateTransform(dx, 0);
            float x = D(36);
            switch (p)
            {
                case "accueil":
                    if (desinstall)
                    {
                        Texte_(g, "Désinstaller Bulle", Titre(22), A(Texte, a), x, D(104));
                        Texte_(g, "L'application, ses raccourcis et son entrée dans Windows vont être supprimés. Tes données (inventaire, historique, corrections apprises, icônes téléchargées) peuvent être gardées pour une prochaine installation.",
                            Corps(10), A(Doux, a), x + D(2), D(150), D(560));
                        Case(g, "garder", x, D(232), "Garder mes données", null, o.GarderDonnees, a);
                        Bouton(g, "annuler", new RectangleF(Width - D(296), Height - D(72), D(120), D(42)), "Annuler", false, false, a);
                        Bouton(g, "go", new RectangleF(Width - D(166), Height - D(72), D(130), D(42)), "Désinstaller", true, false, a);
                    }
                    else
                    {
                        Texte_(g, "Installer Bulle", Titre(22), A(Texte, a), x, D(104));
                        Texte_(g, "Values en direct, inventaire, calculateur de trade et overlay qui reconnaît les pets à l'écran.",
                            Corps(10), A(Doux, a), x + D(2), D(150), D(560));
                        Texte_(g, "DOSSIER D'INSTALLATION", Titre(7.5f), A(Pale, a), x + D(2), D(204));
                        var rc = new RectangleF(x, D(226), D(452), D(40));
                        Remplir(g, A(Panneau, a), rc, D(9)); Contour(g, A(Bord, a), rc, D(9));
                        if (!champ.Visible) Texte_(g, o.Dossier, Corps(10), A(Texte, a), x + D(16), D(236), D(420));
                        Bouton(g, "parcourir", new RectangleF(x + D(462), D(226), D(110), D(40)), "Parcourir…", false, false, a);
                        Case(g, "bureau", x, D(276), "Raccourci sur le Bureau", null, o.Bureau, a);
                        Case(g, "demarrage", x, D(306), "Lancer avec Windows", "(discret, raccourcis prêts)", o.Demarrage, a);
                        Texte_(g, "Sans droits administrateur. Les icônes des pets (~115 Mo) se téléchargent au premier lancement.",
                            Corps(8.5f), A(Pale, a), x + D(2), D(342), D(570));
                        Bouton(g, "annuler", new RectangleF(Width - D(296), Height - D(72), D(120), D(42)), "Annuler", false, false, a);
                        Bouton(g, "go", new RectangleF(Width - D(166), Height - D(72), D(130), D(42)), "Installer", true, false, a);
                    }
                    break;

                case "travail":
                    Texte_(g, desinstall ? "Désinstallation…" : "Installation…", Titre(22), A(Texte, a), x, D(120));
                    Texte_(g, etape, Corps(9.5f), A(Doux, a), x + D(2), D(170), D(560));
                    var barre = new RectangleF(x, D(214), Width - 2 * x, D(8));
                    Remplir(g, A(Bord, a), barre, D(4));
                    float w = (float)(barre.Width * Math.Max(0.02, progAff));
                    Remplir(g, A(Accent, a), new RectangleF(barre.X, barre.Y, w, barre.Height), D(4));
                    // reflet qui glisse sur la barre
                    float pos = (float)((chrono.Elapsed.TotalSeconds * 0.9) % 1.4 - 0.2) * w;
                    if (pos > 0 && pos < w)
                        using (var br = new SolidBrush(A(Color.FromArgb(90, 255, 255, 255), a)))
                            g.FillRectangle(br, barre.X + Math.Max(0, pos - D(30)), barre.Y, Math.Min(D(30), pos), barre.Height);
                    Texte_(g, Math.Round(progAff * 100) + " %", Titre(11), A(Texte, a), x, D(236));
                    break;

                case "fini":
                    float cx = Width / 2f, cy = D(186), rr = D(38);
                    float c1 = (float)Math.Min(1, coche * 1.6), c2 = (float)Math.Max(0, (coche - 0.45) / 0.55);
                    using (var pen = new Pen(A(Vert, a), D(4)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    {
                        if (c1 > 0) g.DrawArc(pen, cx - rr, cy - rr, 2 * rr, 2 * rr, -90, 360 * c1);
                        if (c2 > 0)
                        {
                            var p1 = new PointF(cx - D(16), cy + D(1)); var p2 = new PointF(cx - D(4), cy + D(13)); var p3 = new PointF(cx + D(18), cy - D(12));
                            float t1 = Math.Min(1, c2 * 2), t2 = Math.Max(0, c2 * 2 - 1);
                            g.DrawLine(pen, p1, new PointF(p1.X + (p2.X - p1.X) * t1, p1.Y + (p2.Y - p1.Y) * t1));
                            if (t2 > 0) g.DrawLine(pen, p2, new PointF(p2.X + (p3.X - p2.X) * t2, p2.Y + (p3.Y - p2.Y) * t2));
                        }
                    }
                    string titre = desinstall ? "Désinstallation terminée" : "C'est installé !";
                    using (var f = Titre(20)) { var sz = g.MeasureString(titre, f); Texte_(g, titre, Titre(20), A(Texte, a), cx - sz.Width / 2, D(246)); }
                    using (var f = Corps(10)) { var sz = g.MeasureString(etape, f); Texte_(g, etape, Corps(10), A(Doux, a), cx - sz.Width / 2, D(286)); }
                    if (desinstall) Bouton(g, "quitter", new RectangleF(Width - D(166), Height - D(72), D(130), D(42)), "Fermer", true, false, a);
                    else
                    {
                        Bouton(g, "quitter", new RectangleF(Width - D(296), Height - D(72), D(120), D(42)), "Fermer", false, false, a);
                        Bouton(g, "lancer", new RectangleF(Width - D(166), Height - D(72), D(130), D(42)), "Lancer", true, false, a);
                    }
                    break;

                case "erreur":
                    Texte_(g, "Un problème est survenu", Titre(20), A(Rouge, a), x, D(110));
                    Texte_(g, erreur ?? "", Corps(9.5f), A(Doux, a), x + D(2), D(156), D(560));
                    Bouton(g, "quitter", new RectangleF(Width - D(166), Height - D(72), D(130), D(42)), "Fermer", true, false, a);
                    break;
            }
            g.Restore(etat);
        }

        // ---------- souris ----------

        protected override void OnMouseMove(MouseEventArgs e)
        {
            string s = zones.Where(z => z.Key.Contains(e.Location)).Select(z => z.Value).FirstOrDefault();
            if (s != survol) { survol = s; Cursor = s != null ? Cursors.Hand : Cursors.Default; }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            string id = zones.Where(z => z.Key.Contains(e.Location)).Select(z => z.Value).FirstOrDefault();
            if (id == null)
            {
                if (e.Button == MouseButtons.Left && e.Y < D(90)) { ReleaseCapture(); SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); }
                return;
            }
            if (transition < 1) return;
            switch (id)
            {
                case "fermer": case "annuler": case "quitter": if (page != "travail") Close(); break;
                case "bureau": o.Bureau = !o.Bureau; break;
                case "demarrage": o.Demarrage = !o.Demarrage; break;
                case "garder": o.GarderDonnees = !o.GarderDonnees; break;
                case "parcourir":
                    using (var d = new FolderBrowserDialog { Description = "Dossier d'installation de Bulle", SelectedPath = Directory.Exists(o.Dossier) ? o.Dossier : "" })
                        if (d.ShowDialog(this) == DialogResult.OK)
                        {
                            string ch = d.SelectedPath;
                            if (!ch.TrimEnd('\\').EndsWith(Moteur.Nom, StringComparison.OrdinalIgnoreCase)) ch = Path.Combine(ch, Moteur.Nom);
                            champ.Text = ch;
                        }
                    break;
                case "go": Lancer_(); break;
                case "lancer":
                    try { Process.Start(new ProcessStartInfo(Path.Combine(o.Dossier, Moteur.Exe)) { WorkingDirectory = o.Dossier }); } catch { }
                    Close();
                    break;
            }
        }

        void Lancer_()
        {
            if (string.IsNullOrWhiteSpace(o.Dossier)) return;
            Aller("travail");
            var t = new Thread(() =>
            {
                try
                {
                    Action<double, string> p = (v, s) => BeginInvoke(new Action(() => { progCible = v; etape = s; }));
                    if (desinstall) Moteur.Desinstaller(o, p); else Moteur.Installer(o, p);
                    Thread.Sleep(450);
                    BeginInvoke(new Action(() =>
                    {
                        progAff = 1;
                        if (!desinstall) etape = "Tu le retrouves dans le menu Démarrer" + (o.Bureau ? " et sur le Bureau." : ".");
                        Aller("fini");
                    }));
                }
                catch (Exception ex)
                {
                    BeginInvoke(new Action(() => { erreur = ex.Message; Aller("erreur"); }));
                }
            }) { IsBackground = true };
            t.Start();
        }

        // --apercu : rend les écrans dans des images (vérification sans afficher de fenêtre)
        public void Apercu(string dossier, string prefixe)
        {
            StartPosition = FormStartPosition.Manual;
            Location = new Point(-32000, -32000);
            ShowInTaskbar = false;
            Show();
            Action<string> cliche = nom =>
            {
                Invalidate(); Application.DoEvents();
                using (var b = new Bitmap(Width, Height)) { DrawToBitmap(b, new Rectangle(0, 0, Width, Height)); b.Save(Path.Combine(dossier, prefixe + nom + ".png")); }
            };
            transition = 1; champ.Visible = !desinstall; champ.SelectionLength = 0; ActiveControl = null; cliche("1-accueil");
            pagePrec = "accueil"; page = "travail"; transition = 0.45f; champ.Visible = false; etape = "Copie de web/app.js"; progCible = progAff = 0.62; cliche("2-transition");
            transition = 1; cliche("3-progression");
            pagePrec = null; page = "fini"; etape = desinstall ? "Bulle est désinstallé. Tes données sont conservées." : "Tu le retrouves dans le menu Démarrer et sur le Bureau."; coche = 1; cliche("4-fini");
            Close();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape && page != "travail") Close();
            if (e.KeyCode == Keys.Enter && page == "accueil") Lancer_();
            base.OnKeyDown(e);
        }
    }

    static class Programme
    {
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

        [STAThread]
        static int Main(string[] args)
        {
            try { SetProcessDPIAware(); } catch { }
            bool desinstall = args.Contains("--desinstaller") || Path.GetFileName(Application.ExecutablePath).StartsWith("Desinstaller", StringComparison.OrdinalIgnoreCase);
            var o = new Options
            {
                Test = args.Contains("--test"),
                Silencieux = args.Contains("--silencieux")
            };
            int i = Array.IndexOf(args, "--dossier");
            if (i >= 0 && i + 1 < args.Length) o.Dossier = args[i + 1];
            if (o.Dossier == null)
                o.Dossier = desinstall ? Path.GetDirectoryName(Application.ExecutablePath) : (Moteur.DossierInstalle() ?? Moteur.DossierParDefaut);

            if (o.Silencieux)
            {
                string journal = Path.Combine(Path.GetDirectoryName(o.Dossier.TrimEnd('\\')) ?? ".", "installeur.log");
                var lignes = new List<string>();
                try
                {
                    o.Lancer = false;
                    if (desinstall) Moteur.Desinstaller(o, (v, s) => lignes.Add(Math.Round(v * 100) + " % " + s));
                    else Moteur.Installer(o, (v, s) => lignes.Add(Math.Round(v * 100) + " % " + s));
                    lignes.Add("OK");
                    if (o.Test) File.WriteAllLines(journal, lignes);
                    return 0;
                }
                catch (Exception ex) { lignes.Add("ERREUR " + ex); if (o.Test) File.WriteAllLines(journal, lignes); return 1; }
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            int ia = Array.IndexOf(args, "--apercu");
            if (ia >= 0 && ia + 1 < args.Length)
            {
                o.Dossier = Moteur.DossierParDefaut;
                new Fenetre(false, o).Apercu(args[ia + 1], "installer-");
                new Fenetre(true, o).Apercu(args[ia + 1], "desinstaller-");
                return 0;
            }
            Application.Run(new Fenetre(desinstall, o) { KeyPreview = true });
            return 0;
        }
    }
}
