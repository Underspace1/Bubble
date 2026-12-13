// Point d'entrée. Modes en ligne de commande (pour tester sans ouvrir de fenêtre) :
//   --sync [journal]                 met à jour les values et télécharge les icônes manquantes
//   --selftest journal [scènes]      autotest de la détection sur des écrans synthétiques
//   --render dossier                 rend les écrans de l'appli en PNG (vérification visuelle)
//   --scan-image image.png cols lignes [journal]   analyse une capture d'écran enregistrée
using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace Bulle
{
    static class Program
    {
        [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr v);
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

        public const string Version = "1.2.0";

        [STAThread]
        static int Main(string[] args)
        {
            try { if (!SetProcessDpiAwarenessContext(new IntPtr(-4))) SetProcessDPIAware(); }
            catch { try { SetProcessDPIAware(); } catch { } }

            string racine = AppDomain.CurrentDomain.BaseDirectory;
            // l'exe est dans bin\ : les données vont dans ..\data
            string data = Path.Combine(Path.GetFullPath(Path.Combine(racine, "..")), "data");
            if (!Directory.Exists(Path.Combine(racine, "..", "src"))) data = Path.Combine(racine, "data");
            Stockage.Init(data);
            AppDomain.CurrentDomain.UnhandledException += (s, e) => JournalPlantage(e.ExceptionObject as Exception);
#if !SANS_UI
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) =>
            {
                JournalPlantage(e.Exception);
                if (args.Length > 0 && (args[0] == "--render" || args[0] == "--smoke" || args[0] == "--dev")) Environment.Exit(3);
                MessageBox.Show("Erreur inattendue : " + e.Exception.Message + "\n\nDétails dans data\\erreurs.log", "Bulle", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            };
#endif

            if (args.Length > 0 && args[0] == "--sync") return Sync(args.Length > 1 ? args[1] : Path.Combine(data, "sync.log"));
            if (args.Length > 1 && args[0] == "--selftest")
            {
                Autotest.Lancer(args[1], args.Length > 2 ? int.Parse(args[2]) : 40);
                return 0;
            }
            if (args.Length > 3 && args[0] == "--scan-image") return ScanImage(args);
#if !SANS_UI
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (args.Length > 1 && args[0] == "--render") { Rendu.Tout(args[1]); return 0; }
            string web = Path.GetFullPath(Path.Combine(racine, "..", "web"));
            if (!Directory.Exists(web)) web = Path.Combine(racine, "web");
            bool special = args.Contains("--smoke") || args.Contains("--dev");
            bool seul;
            using (var m = new System.Threading.Mutex(true, "Bulle-instance", out seul))
            {
                if (!seul && !special) { RejoindreInstance(); return 0; }
                Appli.Demarrer(args, web);
            }
#endif
            return 0;
        }

#if !SANS_UI
        // Une instance tourne déjà : on ouvre simplement sa fenêtre.
        static void RejoindreInstance()
        {
            try
            {
                var d = Json.O(Json.Parse(Stockage.Lire("instance.json")));
                string url = "http://localhost:" + (int)Json.N(Json.G(d, "port"), 0) + "/?jeton=" + Json.S(Json.G(d, "jeton"));
                FenetreApp.Ouvrir(url);
            }
            catch { }
        }
#endif

        static void JournalPlantage(Exception ex)
        {
            try { File.AppendAllText(Path.Combine(Stockage.Dossier, "erreurs.log"), DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + ex + "\r\n\r\n"); }
            catch { }
        }

        static int Sync(string journal)
        {
            var log = new StringBuilder();
            Action<string> L = s => { log.AppendLine(DateTime.Now.ToString("HH:mm:ss ") + s); File.WriteAllText(journal, log.ToString()); };
            try
            {
                L("Téléchargement de la value list…");
                var c = Reseau.MettreAJourValues();
                L(string.Format("{0} pets, {1} entrées, {2} avec une value", c.Pets.Count, c.Entrees.Count, c.Entrees.Count(e => e.Valeur > 0)));
                var ids = Reseau.IconesNecessaires(c, false);
                L(ids.Count + " icônes à télécharger");
                int dernier = -1;
                int ok = Reseau.TelechargerIcones(ids, (f, t) => { int p = f * 10 / Math.Max(1, t); if (p != dernier) { dernier = p; L("  " + f + "/" + t); } }, () => false);
                L(ok + " icônes téléchargées");
                var det = new Detecteur();
                det.Construire(c, null);
                L(det.Nombre + " gabarits de détection prêts");
                return 0;
            }
            catch (Exception ex) { L("ERREUR : " + ex); return 1; }
        }

        static int ScanImage(string[] a)
        {
            var cat = Stockage.ChargerCatalogue();
            var det = new Detecteur();
            det.Construire(cat, null);
            Pixels px;
            using (var b = Detecteur.ChargerBitmap(a[1])) px = Pixels.De(b);
            int cols = int.Parse(a[2]), lignes = int.Parse(a[3]);
            if (cols <= 0 || lignes <= 0) Detecteur.DevinerGrille(px, out cols, out lignes);
            var z = new Zone { Rect = new Rectangle(0, 0, px.W, px.H), Colonnes = cols, Lignes = lignes };
            var sb = new StringBuilder();
            sb.AppendLine("Grille " + cols + "×" + lignes);
            for (int l = 0; l < lignes; l++)
                for (int c = 0; c < cols; c++)
                {
                    var r = det.Analyser(px, z.Case(c, l));
                    sb.AppendLine(string.Format("[{0},{1}] {2}", c, l, r.Vide ? "vide" :
                        (r.Nom + " (" + Variantes.Nom(r.Variante) + ") conf " + r.Confiance.ToString("0.00") + " — " +
                         string.Join(", ", r.Top.Skip(1).Take(2).Select(t => t.Nom + " " + t.Score.ToString("0.000"))))));
                }
            File.WriteAllText(a.Length > 4 ? a[4] : Path.Combine(Stockage.Dossier, "scan.log"), sb.ToString());
            return 0;
        }
    }
}
