// Calibrage : capture figée de l'écran, on trace chaque zone, la grille est devinée puis ajustable.
// Un aperçu de la détection s'affiche sur chaque case pour vérifier tout de suite le réglage.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace Bulle
{
    class Calibrage : Form
    {
        readonly string[] etapes;
        public readonly Zone[] Zones;
        readonly Bitmap capture;
        readonly Pixels pixels;
        readonly Rectangle ecran;
        int etape;
        Point? debut;
        Rectangle trace;
        List<ResultatCase> apercu;
        int jeton;

        // image / zoneEcran : pour l'aperçu hors écran (--render), sinon capture réelle de tous les écrans
        public Calibrage(string[] etapes, Zone[] anciennes, Bitmap image = null, Rectangle? zoneEcran = null)
        {
            this.etapes = etapes;
            Zones = new Zone[etapes.Length];
            ecran = zoneEcran ?? SystemInformation.VirtualScreen;
            if (image != null) capture = new Bitmap(image);
            else
            {
                capture = new Bitmap(ecran.Width, ecran.Height);
                using (var g = Graphics.FromImage(capture)) g.CopyFromScreen(ecran.Location, Point.Empty, ecran.Size);
            }
            pixels = Pixels.De(capture);

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Bounds = ecran;
            TopMost = true;
            ShowInTaskbar = false;
            KeyPreview = true;
            DoubleBuffered = true;
            Cursor = Cursors.Cross;
            BackColor = Color.Black;
            Text = "Calibrage";

            for (int i = 0; i < anciennes.Length && i < Zones.Length; i++)
                if (anciennes[i] != null && anciennes[i].Valide)
                    Zones[i] = new Zone { Rect = anciennes[i].Rect, Colonnes = anciennes[i].Colonnes, Lignes = anciennes[i].Lignes };
            ChargerEtape();
        }

        Zone Courante { get { return Zones[etape]; } }

        Rectangle VersClient(Rectangle r) { r.Offset(-ecran.X, -ecran.Y); return r; }

        void ChargerEtape()
        {
            trace = Rectangle.Empty;
            apercu = null;
            if (Courante != null) LancerApercu();
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) { debut = e.Location; trace = Rectangle.Empty; }
            if (e.Button == MouseButtons.Right) Annuler();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (debut == null) return;
            var a = debut.Value;
            trace = Rectangle.FromLTRB(Math.Min(a.X, e.X), Math.Min(a.Y, e.Y), Math.Max(a.X, e.X), Math.Max(a.Y, e.Y));
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (debut == null) return;
            debut = null;
            if (trace.Width < 20 || trace.Height < 20) { trace = Rectangle.Empty; Invalidate(); return; }
            var r = trace;
            r.Offset(ecran.X, ecran.Y);
            int c, l;
            var sous = pixels.Sous(trace);
            Detecteur.DevinerGrille(sous, out c, out l);
            Zones[etape] = new Zone { Rect = r, Colonnes = c, Lignes = l };
            trace = Rectangle.Empty;
            LancerApercu();
            Invalidate();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            var z = Courante;
            switch (e.KeyCode)
            {
                case Keys.Escape: Annuler(); return;
                case Keys.Enter:
                    if (z == null || !z.Valide) return;
                    if (etape < etapes.Length - 1) { etape++; ChargerEtape(); }
                    else { DialogResult = DialogResult.OK; Close(); }
                    return;
                case Keys.Back:
                    if (etape > 0) { etape--; ChargerEtape(); }
                    return;
            }
            if (z == null) return;
            if (e.KeyCode == Keys.Right) z.Colonnes = Math.Min(16, z.Colonnes + 1);
            else if (e.KeyCode == Keys.Left) z.Colonnes = Math.Max(1, z.Colonnes - 1);
            else if (e.KeyCode == Keys.Down) z.Lignes = Math.Min(16, z.Lignes + 1);
            else if (e.KeyCode == Keys.Up) z.Lignes = Math.Max(1, z.Lignes - 1);
            else return;
            LancerApercu();
            Invalidate();
        }

        void Annuler() { DialogResult = DialogResult.Cancel; Close(); }

        // pour --render : grille devinée + aperçu calculés tout de suite
        public void Simuler(Rectangle zoneEcranTracee)
        {
            var local = zoneEcranTracee; local.Offset(-ecran.X, -ecran.Y);
            int c, l;
            Detecteur.DevinerGrille(pixels.Sous(local), out c, out l);
            Zones[etape] = new Zone { Rect = zoneEcranTracee, Colonnes = c, Lignes = l };
            apercu = Appli.AnalyserZone(Zones[etape], pixels.Sous(local));
        }

        public void EtapeSuivante() { if (etape < etapes.Length - 1) { etape++; trace = Rectangle.Empty; apercu = null; } }

        void LancerApercu()
        {
            var z = Courante;
            apercu = null;
            if (z == null || !z.Valide || !Appli.Det.Pret) return;
            int mon = ++jeton;
            var copie = new Zone { Rect = z.Rect, Colonnes = z.Colonnes, Lignes = z.Lignes };
            var local = copie.Rect; local.Offset(-ecran.X, -ecran.Y);
            var px = pixels.Sous(local);
            ThreadPool.QueueUserWorkItem(_ =>
            {
                List<ResultatCase> res;
                try { res = Appli.AnalyserZone(copie, px); } catch { return; }
                try
                {
                    BeginInvoke(new Action(() => { if (mon == jeton) { apercu = res; Invalidate(); } }));
                }
                catch { }
            });
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.DrawImageUnscaled(capture, 0, 0);
            using (var voile = new SolidBrush(Color.FromArgb(150, 0, 0, 0))) g.FillRectangle(voile, ClientRectangle);
            Theme.Qualite(g);

            // zones des étapes : la courante éclairée, les autres rappelées
            for (int i = 0; i < Zones.Length; i++)
            {
                var z = Zones[i];
                if (z == null || !z.Valide) continue;
                var r = VersClient(z.Rect);
                bool cour = i == etape && trace.IsEmpty;
                if (cour || i < etape)
                {
                    g.SetClip(r);
                    g.DrawImageUnscaled(capture, 0, 0);
                    g.ResetClip();
                }
                if (!cour && i != etape)
                {
                    using (var p = new Pen(Theme.Vert, 2)) g.DrawRectangle(p, r);
                    Pastille(g, (i == 0 && Zones.Length > 1 ? "Je donne" : i == 1 ? "Je reçois" : "Zone") + "  " + z.Colonnes + "×" + z.Lignes, new Point(r.X, r.Y - Theme.D(26)), Theme.Vert);
                    continue;
                }
                if (!cour) continue;
                using (var p = new Pen(Color.FromArgb(180, Theme.Accent), 1))
                    for (int c = 0; c < z.Colonnes; c++)
                        for (int l = 0; l < z.Lignes; l++)
                            g.DrawRectangle(p, VersClient(z.Case(c, l)));
                using (var p = new Pen(Theme.Accent, 2)) g.DrawRectangle(p, r);
                Pastille(g, z.Colonnes + " colonnes × " + z.Lignes + " lignes", new Point(r.X, r.Y - Theme.D(26)), Theme.Accent);
                if (apercu != null)
                    foreach (var rc in apercu)
                    {
                        var cr = VersClient(rc.Case);
                        string t = rc.Vide ? "vide" : rc.Nom == null ? "?" : rc.Nom;
                        var col = rc.Vide ? Theme.Pale : rc.Douteux(Appli.Reg.SeuilConfiance) ? Theme.Ambre : Theme.Vert;
                        var tr = new Rectangle(cr.X + 2, cr.Bottom - Theme.D(16), cr.Width - 4, Theme.D(15));
                        using (var b = new SolidBrush(Color.FromArgb(210, 10, 12, 16))) g.FillRectangle(b, tr);
                        Theme.Centre(g, t, Theme.P(7.5f), col, tr);
                    }
            }
            if (!trace.IsEmpty)
            {
                g.SetClip(trace);
                g.DrawImageUnscaled(capture, 0, 0);
                g.ResetClip();
                using (var p = new Pen(Theme.Accent, 2) { DashStyle = DashStyle.Dash }) g.DrawRectangle(p, trace);
            }

            // consignes
            string titre = "Étape " + (etape + 1) + " / " + etapes.Length + " — " + etapes[etape];
            string aide = "Glissez pour tracer  ·  ← → colonnes  ·  ↑ ↓ lignes  ·  Entrée valider  ·  Retour arrière étape précédente  ·  Échap annuler";
            var prim = Screen.PrimaryScreen.Bounds;
            var scr = ecran.IntersectsWith(prim) ? prim : ecran;
            scr.Offset(-ecran.X, -ecran.Y);
            int w = Math.Max(Theme.Mesure(titre, Theme.Gras(12)).Width, Theme.Mesure(aide, Theme.P(9.5f)).Width) + Theme.D(48);
            var boite = new Rectangle(scr.X + (scr.Width - w) / 2, scr.Y + Theme.D(24), w, Theme.D(78));
            Theme.Remplir(g, Theme.Panneau, boite, Theme.D(10));
            Theme.Contour(g, Theme.Bord, boite, Theme.D(10));
            Theme.Centre(g, titre, Theme.Gras(12), Theme.Texte, new Rectangle(boite.X, boite.Y + Theme.D(10), boite.Width, Theme.D(30)));
            Theme.Centre(g, aide, Theme.P(9.5f), Theme.Doux, new Rectangle(boite.X, boite.Y + Theme.D(42), boite.Width, Theme.D(24)));
            if (!Appli.Det.Pret)
                Pastille(g, "Détection en préparation : l'aperçu des cases arrivera ensuite", new Point(boite.X, boite.Bottom + Theme.D(8)), Theme.Ambre);
        }

        static void Pastille(Graphics g, string t, Point p, Color c)
        {
            var s = Theme.Mesure(t, Theme.P(9f));
            var r = new Rectangle(p.X, Math.Max(0, p.Y), s.Width + Theme.D(16), Theme.D(22));
            Theme.Remplir(g, Theme.Panneau, r, Theme.D(5));
            Theme.Contour(g, c, r, Theme.D(5));
            Theme.Centre(g, t, Theme.P(9f), c, r);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) capture.Dispose();
            base.Dispose(disposing);
        }
    }
}
