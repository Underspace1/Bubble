// Détection des pets à l'écran.
//
// Principe :
//  1. Chaque icône (PNG Roblox avec transparence) devient un descripteur 32×32 : couleur + silhouette (alpha),
//     recadré sur la boîte de l'alpha puis mis au carré.
//  2. Pour une case capturée à l'écran, le fond de la case est retrouvé par remplissage depuis les bords
//     (il suit les dégradés et les coins arrondis, s'arrête sur le contour de l'icône). Ce qui reste = l'icône.
//     Le plus gros bloc est gardé, ce qui écarte un « x3 » ou un nom écrit sous l'icône.
//  3. Plusieurs cadrages de la case sont comparés à tous les descripteurs : présélection grossière 4×4,
//     puis score fin (écart de couleur pondéré par la silhouette + écart de silhouette).
//  4. Les corrections faites par l'utilisateur deviennent de nouveaux descripteurs (apprentissage).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace Bulle
{
    class Pixels
    {
        public int W, H;
        public int[] P; // ARGB

        public Pixels(int w, int h) { W = w; H = h; P = new int[w * h]; }

        public static Pixels De(Bitmap b)
        {
            var px = new Pixels(b.Width, b.Height);
            var r = new Rectangle(0, 0, b.Width, b.Height);
            var d = b.LockBits(r, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                for (int y = 0; y < b.Height; y++)
                    Marshal.Copy(IntPtr.Add(d.Scan0, y * d.Stride), px.P, y * b.Width, b.Width);
            }
            finally { b.UnlockBits(d); }
            return px;
        }

        public static Pixels Capture(Rectangle ecran)
        {
            using (var b = new Bitmap(Math.Max(1, ecran.Width), Math.Max(1, ecran.Height), PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(b))
                    g.CopyFromScreen(ecran.X, ecran.Y, 0, 0, b.Size, CopyPixelOperation.SourceCopy);
                return De(b);
            }
        }

        public Pixels Sous(Rectangle r)
        {
            r.Intersect(new Rectangle(0, 0, W, H));
            var s = new Pixels(Math.Max(1, r.Width), Math.Max(1, r.Height));
            for (int y = 0; y < r.Height; y++)
                Array.Copy(P, (r.Y + y) * W + r.X, s.P, y * s.W, r.Width);
            return s;
        }

        public Bitmap VersBitmap()
        {
            var b = new Bitmap(W, H, PixelFormat.Format32bppArgb);
            var d = b.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            for (int y = 0; y < H; y++) Marshal.Copy(P, y * W, IntPtr.Add(d.Scan0, y * d.Stride), W);
            b.UnlockBits(d);
            return b;
        }
    }

    class Desc
    {
        public const int S = 32;
        public byte[] Rgb = new byte[S * S * 3];
        public byte[] M = new byte[S * S];
        public float[] Gc = new float[48];
        public float[] Gm = new float[16];
        public float Masse;

        public byte[] Lisse = new byte[S * S * 3]; // couleur lissée 3×3 (pondérée par M) : sert au score

        public void Finir()
        {
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    int w = 0, r = 0, g = 0, b = 0;
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int xx = x + dx, yy = y + dy;
                            if (xx < 0 || yy < 0 || xx >= S || yy >= S) continue;
                            int p = yy * S + xx;
                            int m = M[p] + 1;
                            w += m; r += m * Rgb[p * 3]; g += m * Rgb[p * 3 + 1]; b += m * Rgb[p * 3 + 2];
                        }
                    int q = (y * S + x) * 3;
                    Lisse[q] = (byte)(r / w); Lisse[q + 1] = (byte)(g / w); Lisse[q + 2] = (byte)(b / w);
                }
            long tot = 0;
            for (int b = 0; b < 16; b++)
            {
                int bx = (b % 4) * 8, by = (b / 4) * 8;
                double w = 0, r = 0, g = 0, bl = 0;
                for (int y = by; y < by + 8; y++)
                    for (int x = bx; x < bx + 8; x++)
                    {
                        int p = y * S + x;
                        int m = M[p];
                        w += m; r += m * Rgb[p * 3]; g += m * Rgb[p * 3 + 1]; bl += m * Rgb[p * 3 + 2];
                    }
                Gm[b] = (float)(w / (64 * 255.0));
                if (w > 0) { Gc[b * 3] = (float)(r / w); Gc[b * 3 + 1] = (float)(g / w); Gc[b * 3 + 2] = (float)(bl / w); }
                tot += (long)w;
            }
            Masse = tot / (S * S * 255f);
        }

        public void Ecrire(BinaryWriter w) { w.Write(Rgb); w.Write(M); }
        public static Desc Lire(BinaryReader r)
        {
            var d = new Desc();
            d.Rgb = r.ReadBytes(S * S * 3);
            d.M = r.ReadBytes(S * S);
            d.Finir();
            return d;
        }

        // Aperçu (pour le débogage et l'autotest)
        public Bitmap Image()
        {
            var b = new Bitmap(S, S);
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    int p = y * S + x;
                    b.SetPixel(x, y, Color.FromArgb(M[p], Rgb[p * 3], Rgb[p * 3 + 1], Rgb[p * 3 + 2]));
                }
            return b;
        }
    }

    class Gabarit
    {
        public Desc D;
        public long Asset;
        public List<KeyValuePair<string, string>> Cibles = new List<KeyValuePair<string, string>>(); // (nom, variante)
        public bool Appris;
    }

    class Candidat
    {
        public string Nom, Variante;
        public float Score;
        public bool Appris;
    }

    class ResultatCase
    {
        public Rectangle Case;          // dans la zone
        public bool Vide;
        public string Nom, Variante;
        public double Confiance;
        public float Score;
        public float Fg, Texture;
        public List<Candidat> Top = new List<Candidat>();
        public ulong Empreinte;
        public Desc Apercu;            // cadrage principal, sert à l'apprentissage
        public Pixels Image;           // la case telle que capturée (affichée lors d'une correction)
        public bool Corrige;
        public string Id { get { return Empreinte.ToString("x16"); } }
        public bool Douteux(double seuil) { return !Vide && (Nom == null || Confiance < seuil); }
    }

    class Detecteur
    {
        const int S = Desc.S;
        const int CAP = 3 * 110 * 110;
        const float PoidsSilhouette = 0.35f;
        const int AAffiner = 12;
        const float PoidsPalette = 0.12f;
        // racine carrée tabulée (distance de couleur moyenne par canal, 0..255) divisée par 255
        static readonly float[] Racines = Enumerable.Range(0, 65026).Select(x => (float)(Math.Sqrt(x) / 255.0)).ToArray();

        List<Gabarit> gabarits = new List<Gabarit>();
        readonly object verrou = new object();
        // Corrections exactes de la session : même image de case => même réponse, sans recalcul.
        readonly Dictionary<ulong, KeyValuePair<string, string>> forces = new Dictionary<ulong, KeyValuePair<string, string>>();
        readonly Dictionary<ulong, ResultatCase> cache = new Dictionary<ulong, ResultatCase>();

        public volatile bool Pret;
        public int Nombre { get { return gabarits.Count; } }
        public int NombreAppris { get { return gabarits.Count(g => g.Appris); } }

        static string FichierCache { get { return Path.Combine(Stockage.Dossier, "gabarits.bin"); } }
        static string FichierAppris { get { return Path.Combine(Stockage.Dossier, "appris.bin"); } }

        // ---------- Construction des gabarits ----------

        public void Construire(Catalogue c, Action<int, int> progression)
        {
            Pret = false;
            // asset -> cibles (préférer les variantes qui ont une value)
            var parAsset = new Dictionary<long, List<KeyValuePair<string, string>>>();
            foreach (var e in c.Entrees.OrderByDescending(x => x.Valeur))
            {
                if (e.Asset <= 0 || Variantes.EstXL(e.Variante)) continue;
                List<KeyValuePair<string, string>> l;
                if (!parAsset.TryGetValue(e.Asset, out l)) parAsset[e.Asset] = l = new List<KeyValuePair<string, string>>();
                l.Add(new KeyValuePair<string, string>(e.Nom, e.Variante));
            }

            var connus = new Dictionary<long, Desc>();
            try
            {
                if (File.Exists(FichierCache))
                    using (var r = new BinaryReader(File.OpenRead(FichierCache)))
                    {
                        if (r.ReadInt32() == S)
                        {
                            int n = r.ReadInt32();
                            for (int i = 0; i < n; i++) { long id = r.ReadInt64(); connus[id] = Desc.Lire(r); }
                        }
                    }
            }
            catch { connus.Clear(); }

            var liste = new List<Gabarit>();
            int fait = 0, total = parAsset.Count;
            bool nouveaux = false;
            foreach (var kv in parAsset)
            {
                fait++;
                if (fait % 50 == 0 && progression != null) progression(fait, total);
                Desc d;
                if (!connus.TryGetValue(kv.Key, out d))
                {
                    string chemin = Reseau.CheminIcone(kv.Key);
                    if (!File.Exists(chemin)) continue;
                    try
                    {
                        using (var b = ChargerBitmap(chemin)) d = DepuisIcone(Pixels.De(b));
                    }
                    catch { continue; }
                    if (d == null) continue;
                    connus[kv.Key] = d;
                    nouveaux = true;
                }
                liste.Add(new Gabarit { D = d, Asset = kv.Key, Cibles = kv.Value });
            }

            if (nouveaux)
            {
                try
                {
                    using (var w = new BinaryWriter(File.Create(FichierCache + ".tmp")))
                    {
                        w.Write(S); w.Write(connus.Count);
                        foreach (var kv in connus) { w.Write(kv.Key); kv.Value.Ecrire(w); }
                    }
                    if (File.Exists(FichierCache)) File.Delete(FichierCache);
                    File.Move(FichierCache + ".tmp", FichierCache);
                }
                catch { }
            }

            // gabarits appris
            try
            {
                if (File.Exists(FichierAppris))
                    using (var r = new BinaryReader(File.OpenRead(FichierAppris)))
                    {
                        if (r.ReadInt32() == S)
                        {
                            int n = r.ReadInt32();
                            for (int i = 0; i < n; i++)
                            {
                                string nom = r.ReadString(), vr = r.ReadString();
                                var d = Desc.Lire(r);
                                var g = new Gabarit { D = d, Appris = true };
                                g.Cibles.Add(new KeyValuePair<string, string>(nom, vr));
                                liste.Add(g);
                            }
                        }
                    }
            }
            catch { }

            lock (verrou) { gabarits = liste; cache.Clear(); }
            Pret = true;
            if (progression != null) progression(total, total);
        }

        public static Bitmap ChargerBitmap(string chemin)
        {
            var octets = File.ReadAllBytes(chemin);
            using (var ms = new MemoryStream(octets))
            using (var img = Image.FromStream(ms))
                return new Bitmap(img);
        }

        public static Desc DepuisIcone(Pixels p)
        {
            int x0 = p.W, y0 = p.H, x1 = -1, y1 = -1;
            var a = new byte[p.W * p.H];
            for (int y = 0; y < p.H; y++)
                for (int x = 0; x < p.W; x++)
                {
                    int i = y * p.W + x;
                    int al = (p.P[i] >> 24) & 255;
                    a[i] = (byte)al;
                    if (al > 40)
                    {
                        if (x < x0) x0 = x; if (x > x1) x1 = x;
                        if (y < y0) y0 = y; if (y > y1) y1 = y;
                    }
                }
            if (x1 < 0) return null;
            int bw = x1 - x0 + 1, bh = y1 - y0 + 1;
            double cote = Math.Max(bw, bh);
            double cx = x0 + bw / 2.0, cy = y0 + bh / 2.0;
            return Echantillonner(p, a, true, cx - cote / 2, cy - cote / 2, cote);
        }

        // Ré-échantillonnage par moyenne de surface vers S×S.
        // pond = true : couleur pondérée par le poids (alpha prémultiplié) ; sinon moyenne simple des pixels.
        static Desc Echantillonner(Pixels p, byte[] poids, bool pond, double x0, double y0, double cote)
        {
            var d = new Desc();
            double pas = cote / S;
            for (int ty = 0; ty < S; ty++)
            {
                double sy0 = y0 + ty * pas, sy1 = sy0 + pas;
                int iy0 = (int)Math.Floor(sy0), iy1 = Math.Max(iy0 + 1, (int)Math.Ceiling(sy1));
                for (int tx = 0; tx < S; tx++)
                {
                    double sx0 = x0 + tx * pas, sx1 = sx0 + pas;
                    int ix0 = (int)Math.Floor(sx0), ix1 = Math.Max(ix0 + 1, (int)Math.Ceiling(sx1));
                    long sw = 0, sr = 0, sg = 0, sb = 0, n = 0, nIn = 0;
                    for (int y = iy0; y < iy1; y++)
                    {
                        for (int x = ix0; x < ix1; x++)
                        {
                            n++;
                            if (x < 0 || y < 0 || x >= p.W || y >= p.H) continue;
                            int i = y * p.W + x;
                            int c = p.P[i];
                            int w = poids[i];
                            int r = (c >> 16) & 255, g = (c >> 8) & 255, b = c & 255;
                            sw += w;
                            if (pond) { sr += w * r; sg += w * g; sb += w * b; }
                            else { sr += r; sg += g; sb += b; }
                            nIn++;
                        }
                    }
                    int t = ty * S + tx;
                    d.M[t] = (byte)(n > 0 ? sw / n : 0);
                    long den = pond ? sw : nIn;
                    if (den > 0)
                    {
                        d.Rgb[t * 3] = (byte)(sr / den);
                        d.Rgb[t * 3 + 1] = (byte)(sg / den);
                        d.Rgb[t * 3 + 2] = (byte)(sb / den);
                    }
                }
            }
            d.Finir();
            return d;
        }

        // ---------- Extraction d'une case ----------

        class Cadrage
        {
            public double Cx, Cy, Cote;
            public bool Plein;
        }

        class Extraction
        {
            public float Fg, Texture, Ecart;
            public int Fond; // couleur du fond de la case
            public Rectangle Boite;
            public Pixels C;
            public byte[] Masque, Plein;
            public List<Desc> Hyp = new List<Desc>();
            public List<Cadrage> Cadres = new List<Cadrage>();

            public Desc Calculer(Cadrage k) { return EchantillonnerFin(C, k.Plein ? Plein : Masque, k.Cx, k.Cy, k.Cote, 3); }
            public Desc CalculerVite(Cadrage k) { return EchantillonnerFin(C, k.Plein ? Plein : Masque, k.Cx, k.Cy, k.Cote, 2); }

            public void Ajouter(double cx, double cy, double cote, bool plein)
            {
                var k = new Cadrage { Cx = cx, Cy = cy, Cote = cote, Plein = plein };
                Cadres.Add(k);
                Hyp.Add(Calculer(k));
            }
        }

        // Échantillonnage sous-pixel d'un carré (centre, côté) vers S×S : 3×3 points bilinéaires par case cible.
        static Desc EchantillonnerFin(Pixels p, byte[] poids, double cx, double cy, double cote, int n)
        {
            double nn = n * n;
            var d = new Desc();
            double pas = cote / S, x0 = cx - cote / 2, y0 = cy - cote / 2;
            int W = p.W, H = p.H;
            for (int ty = 0; ty < S; ty++)
                for (int tx = 0; tx < S; tx++)
                {
                    double sr = 0, sg = 0, sb = 0, sm = 0; int nIn = 0;
                    for (int sy = 0; sy < n; sy++)
                        for (int sx = 0; sx < n; sx++)
                        {
                            double u = x0 + (tx + (sx + 0.5) / n) * pas - 0.5, v = y0 + (ty + (sy + 0.5) / n) * pas - 0.5;
                            if (u < -0.5 || v < -0.5 || u > W - 0.5 || v > H - 0.5) continue;
                            if (u < 0) u = 0; if (v < 0) v = 0;
                            if (u > W - 1) u = W - 1; if (v > H - 1) v = H - 1;
                            int ix = (int)u, iy = (int)v;
                            int ix1 = Math.Min(W - 1, ix + 1), iy1 = Math.Min(H - 1, iy + 1);
                            double fx = u - ix, fy = v - iy;
                            double w00 = (1 - fx) * (1 - fy), w10 = fx * (1 - fy), w01 = (1 - fx) * fy, w11 = fx * fy;
                            int a = iy * W + ix, b = iy * W + ix1, c = iy1 * W + ix, e = iy1 * W + ix1;
                            int pa = p.P[a], pb = p.P[b], pc = p.P[c], pe = p.P[e];
                            sr += w00 * ((pa >> 16) & 255) + w10 * ((pb >> 16) & 255) + w01 * ((pc >> 16) & 255) + w11 * ((pe >> 16) & 255);
                            sg += w00 * ((pa >> 8) & 255) + w10 * ((pb >> 8) & 255) + w01 * ((pc >> 8) & 255) + w11 * ((pe >> 8) & 255);
                            sb += w00 * (pa & 255) + w10 * (pb & 255) + w01 * (pc & 255) + w11 * (pe & 255);
                            sm += w00 * poids[a] + w10 * poids[b] + w01 * poids[c] + w11 * poids[e];
                            nIn++;
                        }
                    int t = ty * S + tx;
                    d.M[t] = (byte)(sm / nn);
                    if (nIn > 0)
                    {
                        d.Rgb[t * 3] = (byte)(sr / nIn);
                        d.Rgb[t * 3 + 1] = (byte)(sg / nIn);
                        d.Rgb[t * 3 + 2] = (byte)(sb / nIn);
                    }
                }
            d.Finir();
            return d;
        }

        // Affinage local du cadrage pour un gabarit : descente par coordonnées sur (côté, x, y).
        static float Affiner(Gabarit g, Extraction ex, Cadrage depart, float scoreDepart, out Cadrage final)
        {
            double cx = depart.Cx, cy = depart.Cy, cote = depart.Cote;
            // bornes : on ne s'écarte pas du cadrage de départ (sinon on peut « zoomer » sur une zone unie)
            double cMin = depart.Cote * 0.9, cMax = depart.Cote * 1.1, dMax = depart.Cote * 0.08;
            float best = scoreDepart;
            double ds = cote * 0.04, dp = Math.Max(0.5, cote * 0.03);
            int evals = 0;
            for (int niveau = 0; niveau < 3 && evals < 36; niveau++)
            {
                bool mieux = true;
                while (mieux && evals < 36)
                {
                    mieux = false;
                    for (int k = 0; k < 6; k++)
                    {
                        double ncx = cx, ncy = cy, nc = cote;
                        switch (k)
                        {
                            case 0: nc += ds; break;
                            case 1: nc -= ds; break;
                            case 2: ncx += dp; break;
                            case 3: ncx -= dp; break;
                            case 4: ncy += dp; break;
                            case 5: ncy -= dp; break;
                        }
                        if (nc < 8 || nc < cMin || nc > cMax || Math.Abs(ncx - depart.Cx) > dMax || Math.Abs(ncy - depart.Cy) > dMax) continue;
                        evals++;
                        float s = ScoreFin(g.D, ex.CalculerVite(new Cadrage { Cx = ncx, Cy = ncy, Cote = nc, Plein = depart.Plein }), ex.Fond, depart.Plein);
                        if (s < best - 1e-4f) { best = s; cx = ncx; cy = ncy; cote = nc; mieux = true; }
                    }
                }
                ds /= 2; dp /= 2;
            }
            final = new Cadrage { Cx = cx, Cy = cy, Cote = cote, Plein = depart.Plein };
            return best;
        }

        // ---------- Palette (départage des variantes d'un même pet) ----------

        // Histogramme : 12 teintes pour les pixels colorés + 3 niveaux de gris, normalisé.
        static float[] Palette(Desc d, int fond, bool composer)
        {
            var h = new float[15];
            int fr = (fond >> 16) & 255, fg = (fond >> 8) & 255, fb = fond & 255;
            for (int p = 0, q = 0; p < S * S; p++, q += 3)
            {
                int r = d.Rgb[q], g = d.Rgb[q + 1], b = d.Rgb[q + 2];
                if (composer)
                {
                    int m = d.M[p], im = 255 - m;
                    r = (m * r + im * fr) / 255; g = (m * g + im * fg) / 255; b = (m * b + im * fb) / 255;
                }
                int mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b));
                float v = mx / 255f, s = mx == 0 ? 0 : (mx - mn) / (float)mx;
                if (s < 0.22f || v < 0.14f) { h[12 + (v < 0.3f ? 0 : v < 0.7f ? 1 : 2)]++; continue; }
                float t;
                int c = mx - mn;
                if (mx == r) t = ((g - b) / (float)c) % 6;
                else if (mx == g) t = (b - r) / (float)c + 2;
                else t = (r - g) / (float)c + 4;
                if (t < 0) t += 6;
                int bin = (int)(t * 2) % 12;
                h[bin] += 0.5f + 0.5f * s; // les couleurs vives comptent davantage
            }
            float tot = h.Sum();
            if (tot > 0) for (int i = 0; i < 15; i++) h[i] /= tot;
            return h;
        }

        static float DistancePalette(float[] a, float[] b)
        {
            float s = 0;
            for (int i = 0; i < a.Length; i++) s += Math.Abs(a[i] - b[i]);
            return s / 2;
        }

        static int Diff(int a, int b)
        {
            return Math.Abs(((a >> 16) & 255) - ((b >> 16) & 255)) + Math.Abs(((a >> 8) & 255) - ((b >> 8) & 255)) + Math.Abs((a & 255) - (b & 255));
        }

        // Masque de premier plan : tout ce que le remplissage depuis les bords n'atteint pas.
        public static byte[] MasquePremierPlan(Pixels c, out float fraction)
        {
            int w = c.W, h = c.H;
            var fond = new bool[w * h];
            var file = new int[w * h];
            int tete = 0, queue = 0;
            const int Pas = 34;
            // Graines : le bord de la cellule, puis des anneaux intérieurs (la case dessinée dans la cellule
            // a souvent un fond différent de l'espace entre les cases). Sur chaque anneau, seuls les pixels
            // proches de la couleur dominante de l'anneau servent de graine : l'icône n'est pas semée.
            foreach (double f in new[] { 0.0, 0.035, 0.07 })
            {
                int ix = (int)(w * f), iy = (int)(h * f);
                if (w - 2 * ix < 6 || h - 2 * iy < 6) continue;
                var anneau = new List<int>();
                for (int x = ix; x < w - ix; x++) { anneau.Add(iy * w + x); anneau.Add((h - 1 - iy) * w + x); }
                for (int y = iy; y < h - iy; y++) { anneau.Add(y * w + ix); anneau.Add(y * w + w - 1 - ix); }
                int mode;
                double part = CouleurDominante(c, anneau, out mode);
                if (f > 0 && part < 0.30) continue;
                foreach (int i in anneau)
                    if (f == 0 || Diff(c.P[i], mode) < 45) Pousser(fond, file, ref queue, i);
            }
            while (tete < queue)
            {
                int i = file[tete++];
                int x = i % w, y = i / w, ci = c.P[i];
                if (x > 0 && !fond[i - 1] && Diff(ci, c.P[i - 1]) < Pas) Pousser(fond, file, ref queue, i - 1);
                if (x < w - 1 && !fond[i + 1] && Diff(ci, c.P[i + 1]) < Pas) Pousser(fond, file, ref queue, i + 1);
                if (y > 0 && !fond[i - w] && Diff(ci, c.P[i - w]) < Pas) Pousser(fond, file, ref queue, i - w);
                if (y < h - 1 && !fond[i + w] && Diff(ci, c.P[i + w]) < Pas) Pousser(fond, file, ref queue, i + w);
            }
            var m = new byte[w * h];
            int n = 0;
            for (int i = 0; i < m.Length; i++) if (!fond[i]) { m[i] = 255; n++; }
            fraction = n / (float)Math.Max(1, m.Length);
            return m;
        }

        // Couleur la plus fréquente (quantifiée) parmi des pixels ; renvoie sa part (0..1).
        static double CouleurDominante(Pixels c, List<int> idx, out int couleur)
        {
            var hist = new Dictionary<int, int>();
            foreach (int i in idx)
            {
                int p = c.P[i];
                int k = (((p >> 16) & 255) >> 4 << 8) | (((p >> 8) & 255) >> 4 << 4) | ((p & 255) >> 4);
                int n; hist.TryGetValue(k, out n); hist[k] = n + 1;
            }
            int best = -1, bn = 0;
            foreach (var kv in hist) if (kv.Value > bn) { bn = kv.Value; best = kv.Key; }
            // moyenne réelle des pixels de ce bac et des bacs voisins
            long r = 0, g = 0, b = 0, n2 = 0;
            foreach (int i in idx)
            {
                int p = c.P[i];
                int pr = (p >> 16) & 255, pg = (p >> 8) & 255, pb = p & 255;
                if (Math.Abs((pr >> 4) - (best >> 8)) <= 1 && Math.Abs((pg >> 4) - ((best >> 4) & 15)) <= 1 && Math.Abs((pb >> 4) - (best & 15)) <= 1)
                { r += pr; g += pg; b += pb; n2++; }
            }
            couleur = n2 > 0 ? (int)((r / n2) << 16 | (g / n2) << 8 | (b / n2)) : 0;
            // part des pixels proches de cette couleur (tolère un dégradé)
            int proches = 0;
            foreach (int i in idx) if (Diff(c.P[i], couleur) < 45) proches++;
            return proches / (double)Math.Max(1, idx.Count);
        }

        static void Pousser(bool[] vu, int[] file, ref int queue, int i)
        {
            if (vu[i]) return;
            vu[i] = true;
            file[queue++] = i;
        }

        // Plus gros bloc continu d'un profil (trous de 2 px tolérés).
        static void PlusGrosBloc(int[] prof, int seuil, out int debut, out int fin)
        {
            debut = 0; fin = prof.Length - 1;
            long meilleur = -1;
            int i = 0;
            while (i < prof.Length)
            {
                if (prof[i] < seuil) { i++; continue; }
                int d = i, f = i, trou = 0;
                long masse = 0;
                int j = i;
                while (j < prof.Length)
                {
                    if (prof[j] >= seuil) { f = j; trou = 0; masse += prof[j]; }
                    else if (++trou > 2) break;
                    j++;
                }
                if (masse > meilleur) { meilleur = masse; debut = d; fin = f; }
                i = j + 1;
            }
        }

        static Extraction Extraire(Pixels c)
        {
            var ex = new Extraction();
            float frac;
            var m = MasquePremierPlan(c, out frac);
            ex.Fg = frac;
            int w = c.W, h = c.H;
            // fond de la case : couleur dominante des pixels de fond situés à l'intérieur (hors bordure de 7 %)
            {
                var idx = new List<int>();
                int mx = Math.Max(1, w * 7 / 100), my = Math.Max(1, h * 7 / 100);
                for (int y = my; y < h - my; y++)
                    for (int x = mx; x < w - mx; x++)
                        if (m[y * w + x] == 0) idx.Add(y * w + x);
                if (idx.Count < 8) for (int i = 0; i < m.Length; i++) if (m[i] == 0) idx.Add(i);
                if (idx.Count == 0) for (int i = 0; i < m.Length; i++) idx.Add(i);
                CouleurDominante(c, idx, out ex.Fond);
            }
            var lignes = new int[h];
            for (int y = 0; y < h; y++) { int s = 0; for (int x = 0; x < w; x++) if (m[y * w + x] != 0) s++; lignes[y] = s; }
            int y0, y1;
            PlusGrosBloc(lignes, Math.Max(2, w * 6 / 100), out y0, out y1);
            var cols = new int[w];
            for (int x = 0; x < w; x++) { int s = 0; for (int y = y0; y <= y1; y++) if (m[y * w + x] != 0) s++; cols[x] = s; }
            int x0, x1;
            PlusGrosBloc(cols, Math.Max(2, (y1 - y0 + 1) * 6 / 100), out x0, out x1);
            ex.Boite = Rectangle.FromLTRB(x0, y0, x1 + 1, y1 + 1);

            ex.C = c;
            ex.Masque = m;
            ex.Plein = new byte[w * h];
            for (int i = 0; i < ex.Plein.Length; i++) ex.Plein[i] = 255;

            double bw = x1 - x0 + 1, bh = y1 - y0 + 1;
            double cote = Math.Max(bw, bh), cx = x0 + bw / 2, cy = y0 + bh / 2;
            foreach (double f in new[] { 1.0, 1.07, 0.94 })
                ex.Ajouter(cx, cy, cote * f, false);
            // Cadrages fixes : les icônes BGSI sont des carrés opaques centrés dans la case. Si le fond de
            // l'icône ressemble à celui de la case, la séparation fuit ; ces cadrages la rendent inutile.
            // Centre : celui du bloc détecté s'il est plausible, sinon le haut de la case (nom éventuel dessous).
            double ccx = w / 2.0, ccy = Math.Min(w, h) / 2.0;
            if (bw > w * 0.5 && bh > w * 0.5) { ccx = (ccx + cx) / 2; ccy = (ccy + cy) / 2; }
            double mn = Math.Min(w, h);
            double dec = Math.Max(1, mn * 0.035);
            foreach (double f in new[] { 0.60, 0.68, 0.76, 0.84, 0.92 })
                for (int oy = -1; oy <= 1; oy++)
                    for (int ox = -1; ox <= 1; ox++)
                        ex.Ajouter(ccx + ox * dec, ccy + oy * dec, mn * f, true);

            // Texture du centre : une case vide (même en dégradé) n'a presque aucun contour.
            int x0c = w / 4, x1c = w * 3 / 4, y0c = h / 4, y1c = h * 3 / 4;
            long tex = 0, nt = 0;
            for (int y = y0c; y < y1c; y++)
                for (int x = x0c; x < x1c; x++)
                {
                    int i = y * w + x;
                    if (Diff(c.P[i], c.P[i + 1]) > 60 || Diff(c.P[i], c.P[i + w]) > 60) tex++;
                    nt++;
                }
            ex.Texture = nt > 0 ? tex / (float)nt : 0;

            // Écart du centre à la couleur de la case (anneau à 8 %) : une case vide reste proche de son fond.
            {
                int ix = Math.Max(1, w * 8 / 100), iy = Math.Max(1, h * 8 / 100);
                var anneau = new List<int>();
                for (int x = ix; x < w - ix; x++) { anneau.Add(iy * w + x); anneau.Add((h - 1 - iy) * w + x); }
                for (int y = iy; y < h - iy; y++) { anneau.Add(y * w + ix); anneau.Add(y * w + w - 1 - ix); }
                int coul;
                CouleurDominante(c, anneau, out coul);
                int loin = 0;
                for (int y = y0c; y < y1c; y++)
                    for (int x = x0c; x < x1c; x++)
                        if (Diff(c.P[y * w + x], coul) > 95) loin++;
                ex.Ecart = nt > 0 ? loin / (float)nt : 0;
            }
            return ex;
        }

        // ---------- Scores ----------

        // L'icône est « posée » sur la couleur de fond de la case (comme le jeu l'affiche),
        // ce qui rend justes les bords semi-transparents et les icônes détourées.
        static float ScoreGrossier(Desc t, Desc c, int fond, bool plein)
        {
            float fr = (fond >> 16) & 255, fg = (fond >> 8) & 255, fb = fond & 255;
            float s = 0;
            for (int b = 0; b < 16; b++)
            {
                float wt = t.Gm[b], wc = c.Gm[b];
                // couleur moyenne du bloc composée sur le fond
                float r = wt * t.Gc[b * 3] + (1 - wt) * fr, g = wt * t.Gc[b * 3 + 1] + (1 - wt) * fg, bl = wt * t.Gc[b * 3 + 2] + (1 - wt) * fb;
                float cr = c.Gc[b * 3], cg = c.Gc[b * 3 + 1], cb = c.Gc[b * 3 + 2];
                if (!plein) { cr = wc * cr + (1 - wc) * fr; cg = wc * cg + (1 - wc) * fg; cb = wc * cb + (1 - wc) * fb; }
                float dr = r - cr, dg = g - cg, db = bl - cb;
                s += (float)Math.Sqrt((dr * dr + dg * dg + db * db) / 3f) / 255f;
                if (!plein) s += PoidsSilhouette * Math.Abs(wt - wc);
            }
            return s / 16;
        }

        static float ScoreFin(Desc t, Desc c, int fond, bool plein)
        {
            int fr = (fond >> 16) & 255, fg = (fond >> 8) & 255, fb = fond & 255;
            long num = 0, sil = 0;
            byte[] tr = t.Lisse, cr = c.Lisse, tm = t.M, cm = c.M;
            for (int p = 0, q = 0; p < S * S; p++, q += 3)
            {
                int wt = tm[p], iw = 255 - wt;
                if (!plein) sil += Math.Abs(wt - cm[p]);
                int r = (wt * tr[q] + iw * fr) / 255, g = (wt * tr[q + 1] + iw * fg) / 255, b = (wt * tr[q + 2] + iw * fb) / 255;
                int dr = r - cr[q], dg = g - cr[q + 1], db = b - cr[q + 2];
                int e = dr * dr + dg * dg + db * db;
                if (e > CAP) e = CAP;
                num += e;
            }
            double coul = Math.Sqrt(num / (double)(S * S)) / 441.67;
            double silh = sil / (255.0 * S * S);
            return (float)(coul + 0.2 * silh);
        }

        // ---------- Analyse ----------

        public static ulong Empreinte(Pixels z, Rectangle r)
        {
            ulong h = 1469598103934665603UL;
            for (int gy = 0; gy < 8; gy++)
                for (int gx = 0; gx < 8; gx++)
                {
                    int x = r.X + (int)((gx + 0.5) * r.Width / 8), y = r.Y + (int)((gy + 0.5) * r.Height / 8);
                    if (x < 0 || y < 0 || x >= z.W || y >= z.H) continue;
                    int c = z.P[y * z.W + x];
                    int l = (((c >> 16) & 255) * 3 + ((c >> 8) & 255) * 6 + (c & 255)) / 10;
                    h ^= (ulong)(l >> 3);
                    h *= 1099511628211UL;
                }
            h ^= (ulong)(r.Width * 7919 + r.Height);
            return h;
        }

        public ResultatCase Analyser(Pixels zone, Rectangle caseLocale)
        {
            ulong emp = Empreinte(zone, caseLocale);
            ResultatCase res;
            lock (verrou)
            {
                if (cache.TryGetValue(emp, out res))
                {
                    var copie = (ResultatCase)res.MemberwiseCloneDeep();
                    copie.Case = caseLocale;
                    return copie;
                }
            }
            var img = zone.Sous(caseLocale);
            res = AnalyserSansCache(img);
            res.Image = img;
            res.Case = caseLocale;
            res.Empreinte = emp;
            lock (verrou)
            {
                KeyValuePair<string, string> f;
                if (forces.TryGetValue(emp, out f)) Appliquer(res, f);
                if (cache.Count > 4000) cache.Clear();
                cache[emp] = res;
            }
            return res;
        }

        static void Appliquer(ResultatCase res, KeyValuePair<string, string> f)
        {
            res.Corrige = true;
            res.Confiance = 1;
            if (f.Key == null) { res.Vide = true; res.Nom = null; res.Variante = null; }
            else { res.Vide = false; res.Nom = f.Key; res.Variante = f.Value; }
        }

        public ResultatCase AnalyserSansCache(Pixels c)
        {
            var res = new ResultatCase();
            var ex = Extraire(c);
            res.Fg = ex.Fg;
            res.Apercu = ex.Hyp[0];
            res.Texture = ex.Texture;
            if (ex.Fg < 0.03f || ex.Boite.Width < 4 || ex.Boite.Height < 4 || ex.Texture < 0.003f || (ex.Texture < 0.02f && (ex.Fg < 0.2f || ex.Ecart < 0.08f))) { res.Vide = true; res.Confiance = 1; return res; }

            List<Gabarit> g;
            lock (verrou) g = gabarits;
            if (g.Count == 0) { res.Confiance = 0; return res; }

            // présélection sur un sous-ensemble de cadrages (les 3 issus de la séparation du fond + le centre de
            // chaque échelle fixe) : l'affinage qui suit rattrape les petits décalages.
            const int K = 24;
            var meilleurs = new Dictionary<Gabarit, float>();
            var cadreDe = new Dictionary<Gabarit, int>();
            int n = g.Count;
            // Couleurs de blocs des gabarits composées une fois sur le fond de cette case (tableaux contigus).
            float fr = (ex.Fond >> 16) & 255, fgc = (ex.Fond >> 8) & 255, fb = ex.Fond & 255;
            var tc = new float[n * 48];
            var tm = new float[n * 16];
            for (int i = 0; i < n; i++)
            {
                var d = g[i].D;
                for (int b = 0; b < 16; b++)
                {
                    float w = d.Gm[b];
                    tm[i * 16 + b] = w;
                    tc[i * 48 + b * 3] = w * d.Gc[b * 3] + (1 - w) * fr;
                    tc[i * 48 + b * 3 + 1] = w * d.Gc[b * 3 + 1] + (1 - w) * fgc;
                    tc[i * 48 + b * 3 + 2] = w * d.Gc[b * 3 + 2] + (1 - w) * fb;
                }
            }
            var topS = new float[K]; var topI = new int[K];
            var cc = new float[48];
            for (int h = 0; h < ex.Hyp.Count; h++)
            {
                var cand = ex.Hyp[h];
                bool plein = ex.Cadres[h].Plein;
                for (int b = 0; b < 16; b++)
                {
                    float wc = cand.Gm[b];
                    for (int k = 0; k < 3; k++)
                    {
                        float f = k == 0 ? fr : k == 1 ? fgc : fb;
                        cc[b * 3 + k] = plein ? cand.Gc[b * 3 + k] : wc * cand.Gc[b * 3 + k] + (1 - wc) * f;
                    }
                }
                int nTop = 0;
                float pire = float.MaxValue;
                for (int i = 0; i < n; i++)
                {
                    float s = 0;
                    int o = i * 48, om = i * 16;
                    for (int b = 0; b < 16; b++)
                    {
                        float dr = tc[o + b * 3] - cc[b * 3], dg = tc[o + b * 3 + 1] - cc[b * 3 + 1], db = tc[o + b * 3 + 2] - cc[b * 3 + 2];
                        s += Racines[(int)((dr * dr + dg * dg + db * db) * (1f / 3f))];
                        if (!plein) s += PoidsSilhouette * Math.Abs(tm[om + b] - cand.Gm[b]);
                    }
                    if (nTop == K && s >= pire) continue;
                    // insertion triée dans le top K
                    int p = nTop < K ? nTop++ : K - 1;
                    while (p > 0 && topS[p - 1] > s) { topS[p] = topS[p - 1]; topI[p] = topI[p - 1]; p--; }
                    topS[p] = s; topI[p] = i;
                    if (nTop == K) pire = topS[K - 1];
                }
                for (int t = 0; t < nTop; t++)
                {
                    var gab = g[topI[t]];
                    float s = ScoreFin(gab.D, cand, ex.Fond, plein);
                    if (gab.Appris) s *= 0.97f; // une correction de l'utilisateur prime à score égal
                    float ancien;
                    if (!meilleurs.TryGetValue(gab, out ancien) || s < ancien) { meilleurs[gab] = s; cadreDe[gab] = h; }
                }
            }

            // affinage du cadrage pour les meilleurs candidats
            var cadreFinal = new Dictionary<Gabarit, Cadrage>();
            foreach (var gab in meilleurs.OrderBy(kv => kv.Value).Take(AAffiner).Select(kv => kv.Key).ToList())
            {
                Cadrage fin;
                float s = Affiner(gab, ex, ex.Cadres[cadreDe[gab]], meilleurs[gab] / (gab.Appris ? 0.97f : 1f), out fin);
                if (gab.Appris) s *= 0.97f;
                if (s < meilleurs[gab]) meilleurs[gab] = s;
                cadreFinal[gab] = fin;
            }

            // départage par la palette : les variantes d'un même pet diffèrent surtout par leurs couleurs
            var finalistes = meilleurs.OrderBy(kv => kv.Value).Take(8).Select(kv => kv.Key).ToList();
            var notes = new Dictionary<Gabarit, float>();
            foreach (var gab in finalistes)
            {
                Cadrage k;
                if (!cadreFinal.TryGetValue(gab, out k)) k = ex.Cadres[cadreDe[gab]];
                var vu = ex.Calculer(k);
                float dp = DistancePalette(Palette(gab.D, ex.Fond, true), Palette(vu, ex.Fond, false));
                notes[gab] = meilleurs[gab] + PoidsPalette * dp;
            }
            meilleurs = notes; // seuls les finalistes, tous notés de la même façon

            // regroupe par (nom, variante)
            var parCible = new Dictionary<string, Candidat>();
            foreach (var kv in meilleurs)
            {
                var cible = kv.Key.Cibles[0];
                string cle = cible.Key + "|" + cible.Value;
                Candidat cd;
                if (!parCible.TryGetValue(cle, out cd) || kv.Value < cd.Score)
                    parCible[cle] = new Candidat { Nom = cible.Key, Variante = cible.Value, Score = kv.Value, Appris = kv.Key.Appris };
            }
            res.Top = parCible.Values.OrderBy(x => x.Score).Take(6).ToList();
            if (res.Top.Count == 0) return res;

            float s1 = res.Top[0].Score;
            float s2 = res.Top.Count > 1 ? res.Top[1].Score : s1 + 0.2f;
            res.Score = s1;
            double qualite = Bornes((0.30 - s1) / 0.22);
            double marge = Bornes((s2 - s1) / 0.04);
            res.Confiance = qualite * 0.5 + marge * 0.5;
            if ((s1 > 0.48 && ex.Fg < 0.10f) || (res.Confiance < 0.3 && ex.Fg < 0.12f)) { res.Vide = true; res.Confiance = 0.6; return res; }
            res.Nom = res.Top[0].Nom;
            res.Variante = res.Top[0].Variante;
            return res;
        }

        static double Bornes(double v) { return v < 0 ? 0 : v > 1 ? 1 : v; }

        // Diagnostic (autotest) : meilleur score fin et meilleur score grossier d'une cible donnée.
        public string Diagnostic(Pixels c, string nom, string variante)
        {
            var ex = Extraire(c);
            List<Gabarit> g;
            lock (verrou) g = gabarits;
            var gab = g.FirstOrDefault(x => x.Cibles[0].Key == nom && x.Cibles[0].Value == variante);
            if (gab == null) return "gabarit absent";
            float bf = float.MaxValue, bg = float.MaxValue; int hf = -1;
            int rangGrossier = int.MaxValue;
            for (int h = 0; h < ex.Hyp.Count; h++)
            {
                bool pl = ex.Cadres[h].Plein;
                float f = ScoreFin(gab.D, ex.Hyp[h], ex.Fond, pl);
                float sg = ScoreGrossier(gab.D, ex.Hyp[h], ex.Fond, pl);
                if (f < bf) { bf = f; hf = h; }
                if (sg < bg) bg = sg;
                int rang = 0;
                foreach (var o in g) if (ScoreGrossier(o.D, ex.Hyp[h], ex.Fond, pl) < sg) rang++;
                rangGrossier = Math.Min(rangGrossier, rang);
            }
            return string.Format("vrai : fin {0:0.000} (hyp {1}), rang grossier {2}", bf, hf, rangGrossier);
        }

        // ---------- Apprentissage ----------

        // nom == null : « cette case est vide / à ignorer »
        public void Corriger(ResultatCase r, string nom, string variante, bool apprendre)
        {
            lock (verrou)
            {
                forces[r.Empreinte] = new KeyValuePair<string, string>(nom, variante);
                cache.Remove(r.Empreinte);
            }
            Appliquer(r, new KeyValuePair<string, string>(nom, variante));
            if (!apprendre || nom == null || r.Apercu == null || r.Apercu.Masse < 0.05f) return;
            var g = new Gabarit { D = r.Apercu, Appris = true };
            g.Cibles.Add(new KeyValuePair<string, string>(nom, variante));
            lock (verrou)
            {
                var l = new List<Gabarit>(gabarits);
                l.Add(g);
                gabarits = l;
                cache.Clear();
            }
            SauverAppris();
        }

        public void OublierApprentissage()
        {
            lock (verrou)
            {
                gabarits = gabarits.Where(x => !x.Appris).ToList();
                forces.Clear();
                cache.Clear();
            }
            try { if (File.Exists(FichierAppris)) File.Delete(FichierAppris); } catch { }
        }

        void SauverAppris()
        {
            List<Gabarit> l;
            lock (verrou) l = gabarits.Where(x => x.Appris).ToList();
            try
            {
                using (var w = new BinaryWriter(File.Create(FichierAppris + ".tmp")))
                {
                    w.Write(S); w.Write(l.Count);
                    foreach (var g in l) { w.Write(g.Cibles[0].Key); w.Write(g.Cibles[0].Value); g.D.Ecrire(w); }
                }
                if (File.Exists(FichierAppris)) File.Delete(FichierAppris);
                File.Move(FichierAppris + ".tmp", FichierAppris);
            }
            catch { }
        }

        public void ViderCache() { lock (verrou) cache.Clear(); }

        // ---------- Grille automatique ----------

        // Devine le nombre de colonnes et de lignes d'une zone à partir de la périodicité des contours.
        public static void DevinerGrille(Pixels z, out int colonnes, out int lignes)
        {
            var lum = new int[z.W * z.H];
            for (int i = 0; i < lum.Length; i++) { int c = z.P[i]; lum[i] = (((c >> 16) & 255) * 3 + ((c >> 8) & 255) * 6 + (c & 255)) / 10; }
            // Profil : pour chaque colonne (ligne), nombre de pixels portant un contour franc.
            // Les bords des cases forment des contours continus sur toute la hauteur, les icônes non.
            var px = new double[z.W];
            var py = new double[z.H];
            for (int y = 0; y < z.H; y++)
                for (int x = 0; x < z.W - 1; x++)
                    if (Math.Abs(lum[y * z.W + x + 1] - lum[y * z.W + x]) > 14) px[x]++;
            for (int y = 0; y < z.H - 1; y++)
                for (int x = 0; x < z.W; x++)
                    if (Math.Abs(lum[(y + 1) * z.W + x] - lum[y * z.W + x]) > 14) py[y]++;
            colonnes = Peigne(px);
            lignes = Peigne(py);
        }

        // Teste n = 2..12 cases : les frontières k·L/n doivent toutes tomber sur un contour fort.
        // On garde le plus grand n presque aussi bon que le meilleur (n = 2 passe aussi quand n = 4 est juste).
        static int Peigne(double[] p)
        {
            int L = p.Length;
            if (L < 24) return 1;
            var tri = p.OrderBy(v => v).ToArray();
            double mediane = tri[L / 2] + 1;
            double fond = tri[L * 9 / 10] + 1;
            var scores = new double[13];
            double best = 0;
            for (int n = 2; n <= 12; n++)
            {
                double pas = L / (double)n;
                if (pas < 18) break;
                int fen = Math.Max(3, (int)(pas * 0.12));
                double mini = double.MaxValue;
                for (int k = 1; k < n; k++)
                {
                    int c = (int)Math.Round(k * pas);
                    double m = 0;
                    for (int x = Math.Max(0, c - fen); x <= Math.Min(L - 1, c + fen); x++) m = Math.Max(m, p[x]);
                    mini = Math.Min(mini, m);
                }
                scores[n] = mini / mediane;
                if (scores[n] > best) best = scores[n];
            }
            // il faut que les frontières ressortent nettement du reste de la zone
            if (best < 1.8 || best * mediane < fond * 0.9) return 1;
            int choix = 1;
            for (int n = 2; n <= 12; n++) if (scores[n] >= best * 0.8) choix = n;
            return choix;
        }
    }

    static class Extensions
    {
        public static ResultatCase MemberwiseCloneDeep(this ResultatCase r)
        {
            return new ResultatCase
            {
                Case = r.Case, Vide = r.Vide, Nom = r.Nom, Variante = r.Variante, Confiance = r.Confiance, Score = r.Score,
                Fg = r.Fg, Top = r.Top, Empreinte = r.Empreinte, Apercu = r.Apercu, Corrige = r.Corrige, Image = r.Image, Texture = r.Texture
            };
        }
    }
}
