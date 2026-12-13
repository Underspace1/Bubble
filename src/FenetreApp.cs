// La fenêtre de l'application = Edge en mode « application » (sans barre d'adresse), avec un profil dédié
// rangé dans data\edge. Repli sur le navigateur par défaut si Edge est introuvable.
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace Bulle
{
    static class FenetreApp
    {
        delegate bool EnumProc(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int c);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);

        public const string Titre = "Bulle";
        static DateTime dernierLancement = DateTime.MinValue;

        public static IntPtr Trouver()
        {
            IntPtr trouve = IntPtr.Zero;
            EnumWindows((h, l) =>
            {
                if (!IsWindowVisible(h)) return true;
                var t = new StringBuilder(256); GetWindowText(h, t, 256);
                var c = new StringBuilder(64); GetClassName(h, c, 64);
                if (c.ToString() == "Chrome_WidgetWin_1" && t.ToString().StartsWith(Titre)) { trouve = h; return false; }
                return true;
            }, IntPtr.Zero);
            return trouve;
        }

        public static bool Ouverte { get { return Trouver() != IntPtr.Zero; } }

        static string Edge()
        {
            foreach (var b in new[] { Environment.GetEnvironmentVariable("ProgramFiles(x86)"), Environment.GetEnvironmentVariable("ProgramFiles") })
            {
                if (b == null) continue;
                string p = Path.Combine(b, @"Microsoft\Edge\Application\msedge.exe");
                if (File.Exists(p)) return p;
            }
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\msedge.exe"))
                {
                    var p = k == null ? null : k.GetValue("") as string;
                    if (p != null && File.Exists(p)) return p;
                }
            }
            catch { }
            return null;
        }

        // Ouvre la fenêtre (ou la ramène au premier plan). « suite » : partie après # (ex. « overlay »).
        public static void Ouvrir(string url, string suite = null)
        {
            var h = Trouver();
            if (h != IntPtr.Zero)
            {
                if (IsIconic(h)) ShowWindow(h, 9);
                SetForegroundWindow(h);
                if (suite != null) Appli.Srv.Diffuser("aller", suite);
                return;
            }
            if ((DateTime.Now - dernierLancement).TotalSeconds < 4) return; // déjà en cours d'ouverture
            dernierLancement = DateTime.Now;
            string cible = url + (suite != null ? "#" + suite : "");
            string edge = Edge();
            try
            {
                if (edge != null)
                {
                    string profil = Path.Combine(Stockage.Dossier, "edge");
                    Process.Start(new ProcessStartInfo(edge,
                        "--app=\"" + cible + "\" --user-data-dir=\"" + profil + "\" --window-size=1400,900 --no-first-run --no-default-browser-check --disable-features=Translate,msEdgeSidebarV2")
                    { UseShellExecute = false });
                }
                else Process.Start(cible);
            }
            catch { try { Process.Start(cible); } catch { } }
        }

        // Ouvre bgsi.io dans une fenêtre d'application qui partage le profil de Bulle :
        // la connexion faite sur le site (Roblox) y reste mémorisée. Bulle ne lit jamais cette session.
        public static void OuvrirSite(string url)
        {
            string edge = Edge();
            try
            {
                if (edge == null) { Process.Start(url); return; }
                Process.Start(new ProcessStartInfo(edge,
                    "--app=\"" + url + "\" --user-data-dir=\"" + Path.Combine(Stockage.Dossier, "edge") + "\" --window-size=1280,860 --no-first-run --no-default-browser-check")
                { UseShellExecute = false });
            }
            catch { try { Process.Start(url); } catch { } }
        }

        public static bool Minimiser()
        {
            var h = Trouver();
            if (h == IntPtr.Zero || IsIconic(h)) return false;
            ShowWindow(h, 6);
            return true;
        }

        public static void Restaurer()
        {
            var h = Trouver();
            if (h == IntPtr.Zero) return;
            ShowWindow(h, 9);
            SetForegroundWindow(h);
        }
    }
}
