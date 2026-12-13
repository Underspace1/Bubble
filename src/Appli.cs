// État partagé, serveur local, icône de notification, raccourcis globaux, boucle de scan, actions.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Bulle
{
    // Résultat d'un passage de scan sur les deux zones du trade.
    class EtatTrade
    {
        public List<ResultatCase> Donne = new List<ResultatCase>();
        public List<ResultatCase> Recoit = new List<ResultatCase>();
        public DateTime Quand = DateTime.Now;
        public bool Reconnu = true;   // l'écran ressemble à un trade
        public double DureeMs;

        public IEnumerable<ResultatCase> Toutes { get { return Donne.Concat(Recoit); } }
    }

    static class Appli
    {
        public static Catalogue Cat;
        public static Detecteur Det = new Detecteur();
        public static Reglages Reg = new Reglages();
        public static List<Ligne> Inventaire = new List<Ligne>();
        public static List<TradeEnregistre> Historique = new List<TradeEnregistre>();
        public static List<Ligne> CalcDonne = new List<Ligne>(), CalcRecoit = new List<Ligne>();
        public static Dictionary<ulong, int> Quantites = new Dictionary<ulong, int>(); // quantités corrigées par case
        static readonly Dictionary<string, ResultatCase> casesConnues = new Dictionary<string, ResultatCase>();

        public static Serveur Srv;
        public static Bandeau Ov;
        public static Marqueurs Marq;
        static Control pompe;
        static NotifyIcon icone;
        static Raccourcis raccourcis;
        static DateTime demarrage = DateTime.Now;

        public static bool Test; // --smoke : rien n'est enregistré, pas de fenêtre visible

        public static void Demarrer(string[] args, string dossierWeb)
        {
            Theme.Init();
            int iSmoke = Array.IndexOf(args, "--smoke");
            Test = iSmoke >= 0;
            Reg = Test ? new Reglages
            {
                ZoneDonne = new Zone { Rect = new Rectangle(0, 0, 320, 160), Colonnes = 4, Lignes = 2 },
                ZoneRecoit = new Zone { Rect = new Rectangle(320, 0, 320, 160), Colonnes = 4, Lignes = 2 },
                Marqueurs = false
            } : Stockage.ChargerReglages();
            Inventaire = Stockage.ChargerInventaire();
            Historique = Stockage.ChargerHistorique();
            Cat = Stockage.ChargerCatalogue();
            Compte.Charger();
            bool dev = args.Contains("--dev"); // serveur seul + données de démo en mémoire (vérification de la web app)
            if (dev) { Test = true; Reg = new Reglages(); Rendu.Demo(); }

            pompe = new Control();
            pompe.CreateControl();
            var h = pompe.Handle;

            Srv = new Serveur();
            Srv.Demarrer(dossierWeb);
            if (!Test) Stockage.Ecrire("instance.json", Json.Write(new Dictionary<string, object> { { "port", Srv.Port }, { "jeton", Srv.Jeton } }));

            if (Cat != null) PreparerDetection();
            Ov = new Bandeau();
            Marq = new Marqueurs();

            if (dev)
            {
                File.WriteAllText(Path.Combine(Stockage.Dossier, "dev-url.txt"), Srv.Url);
                Application.Run();
                return;
            }
            icone = new NotifyIcon { Icon = Theme.IconeAppli(), Text = "Bulle", Visible = !Test };
            icone.ContextMenuStrip = MenuIcone();
            Menu = new MenuDemarrer();
            icone.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) Menu.Basculer(); };
            icone.BalloonTipClicked += (s, e) => OuvrirApp("accueil");

            raccourcis = new Raccourcis();
            raccourcis.Ajouter(1, Keys.B, () => BasculerOverlay());
            raccourcis.Ajouter(2, Keys.P, () => Pause(!enPause));
            raccourcis.Ajouter(3, Keys.K, () => Calibrer(false));
            raccourcis.Ajouter(4, Keys.S, () => EnregistrerTradeEnCours());

            new Thread(BoucleScan) { IsBackground = true, Name = "scan" }.Start();

            if (Cat == null || (DateTime.Now - Cat.MiseAJour).TotalHours > 12) Synchroniser(Cat == null, true);

            bool overlaySeul = args.Contains("--overlay");
            bool fond = args.Contains("--fond"); // lancé avec Windows : reste discret dans la zone de notification
            if (overlaySeul || Test) BasculerOverlay();
            if (!overlaySeul && !Test && !fond) OuvrirApp(null);

            // quitte quand la fenêtre est fermée et que l'overlay n'est pas affiché (sauf lancement avec Windows)
            var garde = new System.Windows.Forms.Timer { Interval = 2000 };
            garde.Tick += (s, e) =>
            {
                if (Test || fond) return;
                if (Srv.NbClients == 0 && !OverlayVisible && (DateTime.Now - Srv.DerniereActivite).TotalSeconds > 8 && (DateTime.Now - demarrage).TotalSeconds > 40)
                    Quitter();
            };
            garde.Start();

            if (Test) Fumee(args.Length > iSmoke + 1 ? args[iSmoke + 1] : Path.Combine(Stockage.Dossier, "smoke.log"));

            Application.Run();
            icone.Visible = false;
            raccourcis.Dispose();
        }

        public static MenuDemarrer Menu;
        public static void MajMenu() { if (Menu != null && Menu.Visible) Menu.Rafraichir(); }

        // Notification Windows quand les values de tes pets ou de tes favoris changent
        static void Signaler(List<Dictionary<string, object>> v)
        {
            if (v == null || v.Count == 0) return;
            Diffuser("alertes", new Dictionary<string, object> { { "liste", v.Cast<object>().ToList() } });
            if (icone == null || !icone.Visible) return;
            var lignes = v.Take(3).Select(x =>
            {
                double p = (double)x["pct"];
                string var_ = (string)x["variante"];
                return (p > 0 ? "▲ " : "▼ ") + (var_ == "normal" ? "" : Variantes.Nom(var_) + " ") + x["nom"] + "  " + Fmt.Court((double)x["avant"]) + " → " + Fmt.Court((double)x["apres"]) + " (" + Fmt.Pct(p) + ")";
            });
            string texte = string.Join("\n", lignes) + (v.Count > 3 ? "\n+ " + (v.Count - 3) + " autre(s)" : "");
            icone.ShowBalloonTip(8000, "Bulle · values mises à jour", texte, ToolTipIcon.None);
        }

        static void Fumee(string journal)
        {
            var debut = DateTime.Now;
            var minuteur = new System.Windows.Forms.Timer { Interval = 500 };
            minuteur.Tick += (s, e) =>
            {
                var d = Dernier;
                if (d == null && (DateTime.Now - debut).TotalSeconds < 20) return;
                minuteur.Stop();
                var sb = new System.Text.StringBuilder();
                sb.AppendLine("Catalogue : " + (Cat == null ? "absent" : Cat.Pets.Count + " pets"));
                sb.AppendLine("Détection prête : " + Det.Pret + " (" + Det.Nombre + " modèles)");
                sb.AppendLine("Raccourcis enregistrés : " + raccourcis.Nombre + "/4");
                sb.AppendLine("Serveur : port " + Srv.Port);
                sb.AppendLine("Overlay visible : " + Ov.Visible);
                sb.AppendLine(d == null ? "Aucun scan reçu en 20 s" :
                    string.Format("Scan reçu : {0} + {1} cases, {2:0} ms, écran de trade reconnu : {3}", d.Donne.Count, d.Recoit.Count, d.DureeMs, d.Reconnu));
                File.WriteAllText(journal, sb.ToString());
                Quitter();
            };
            minuteur.Start();
        }

        static ContextMenuStrip MenuIcone()
        {
            var m = new ContextMenuStrip { Renderer = new ToolStripProfessionalRenderer(), Font = Theme.P(9.5f) };
            m.Items.Add("Ouvrir Bulle", null, (s, e) => OuvrirApp(null));
            m.Items.Add("Overlay de trade  (Ctrl+Maj+B)", null, (s, e) => BasculerOverlay());
            m.Items.Add("Calibrer les zones  (Ctrl+Maj+K)", null, (s, e) => Calibrer(false));
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add("Quitter", null, (s, e) => Quitter());
            return m;
        }

        public static void OuvrirApp(string suite) { if (!Test) FenetreApp.Ouvrir(Srv.Url, suite); }

        static bool quitte;
        public static void Quitter()
        {
            if (quitte) return;
            quitte = true;
            arret = true;
            reveil.Set();
            if (!Test) Stockage.SauverReglages(Reg);
            if (icone != null) icone.Visible = false;
            Application.Exit();
        }

        // ---------- fil de l'interface ----------

        public static void SurUI(Action a)
        {
            if (pompe != null && pompe.IsHandleCreated) { try { pompe.BeginInvoke(a); } catch { } }
        }

        public static T SurUISync<T>(Func<T> f)
        {
            if (pompe == null || !pompe.IsHandleCreated || !pompe.InvokeRequired) return f();
            return (T)pompe.Invoke(f);
        }

        public static void Diffuser(string type, object o) { if (Srv != null) Srv.Diffuser(type, o); }
        public static void Statut(string t) { Diffuser("statut", new Dictionary<string, object> { { "texte", t } }); }
        public static void SignalerDonnees() { Diffuser("donnees", new Dictionary<string, object>()); }

        // ---------- détection ----------

        public static volatile bool PreparationEnCours;

        public static void PreparerDetection()
        {
            if (PreparationEnCours || Cat == null) return;
            PreparationEnCours = true;
            var c = Cat;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try { Det.Construire(c, null); } catch { }
                PreparationEnCours = false;
                SurUI(() => { Statut("Détection prête : " + Det.Nombre + " icônes"); SignalerDonnees(); if (Ov != null) Ov.Rafraichir(); });
            });
        }

        public static ResultatCase CaseConnue(string id)
        {
            lock (casesConnues) { ResultatCase r; return casesConnues.TryGetValue(id ?? "", out r) ? r : null; }
        }

        static void Retenir(IEnumerable<ResultatCase> l)
        {
            lock (casesConnues)
            {
                if (casesConnues.Count > 2000) casesConnues.Clear();
                foreach (var r in l) casesConnues[r.Id] = r;
            }
        }

        public static void Corriger(string id, string nom, string variante, int q, bool vide)
        {
            var r = CaseConnue(id);
            if (r == null) return;
            if (vide) Det.Corriger(r, null, null, false);
            else
            {
                Det.Corriger(r, nom, variante, true);
                Quantites[r.Empreinte] = Math.Max(1, q);
            }
            ForcerScan();
        }

        // ---------- synchronisation ----------

        public static volatile bool SynchroEnCours;

        static void Progression(string texte, double v, bool fini = false)
        {
            Diffuser("progression", new Dictionary<string, object> { { "texte", texte }, { "valeur", v }, { "fini", fini } });
        }

        public static void Synchroniser(bool icones, bool values)
        {
            if (SynchroEnCours) return;
            SynchroEnCours = true;
            new Thread(() =>
            {
                string fin;
                try
                {
                    Catalogue c = Cat;
                    if (values)
                    {
                        Progression("Téléchargement de la value list…", 0.02);
                        var avant = Cat;
                        c = Reseau.MettreAJourValues();
                        var cc = c;
                        SurUI(() =>
                        {
                            Cat = cc; PreparerDetection(); Diffuser("catalogue", new Dictionary<string, object>());
                            Compte.NoterValue();
                            Signaler(Compte.Variations(avant, cc));
                        });
                        // le compte lié est rafraîchi en même temps que les values (au plus toutes les 6 h)
                        var dm = Compte.Donnees;
                        DateTime maj;
                        if (dm != null && (!DateTime.TryParse(Json.S(Json.G(dm, "maj")), out maj) || (DateTime.Now - maj).TotalHours > 6))
                        { try { Compte.Actualiser(); SurUI(MajMenu); } catch { } }
                    }
                    var ids = c == null ? new List<long>() : Reseau.IconesNecessaires(c, false);
                    if (ids.Count > 0 && (icones || ids.Count < 400))
                    {
                        int n = Reseau.TelechargerIcones(ids, (f, t) => Progression("Icônes : " + f + " / " + t, f / (double)Math.Max(1, t)), () => quitte);
                        fin = n + " icônes téléchargées.";
                        var cc = c;
                        SurUI(() => { Cat = cc; PreparerDetection(); });
                    }
                    else if (ids.Count > 0) fin = "Values à jour. " + ids.Count + " icônes manquent encore.";
                    else fin = "Tout est à jour.";
                }
                catch (Exception ex) { fin = "Échec : " + ex.Message; }
                SynchroEnCours = false;
                Progression(fin, 1, true);
                SurUI(SignalerDonnees);
            }) { IsBackground = true }.Start();
        }

        // ---------- actions demandées par la web app ----------

        public static void Action(string nom, Dictionary<string, object> d)
        {
            switch (nom)
            {
                case "sync": Synchroniser(false, true); break;
                case "icones": Synchroniser(true, false); break;
                case "overlay": BasculerOverlay(); break;
                case "pause": Pause(!enPause); break;
                case "calibrer": Calibrer(false); break;
                case "calibrerInventaire": Calibrer(true); break;
                case "scanInventaire": ScannerInventaire(); break;
                case "oublier": Det.OublierApprentissage(); SignalerDonnees(); break;
                case "autotest": Autotest(); break;
                case "enregistrerTrade": EnregistrerTradeEnCours(); break;
                case "quitter": Quitter(); break;
                case "bgsi": FenetreApp.OuvrirSite("https://bgsi.io/" + (Json.S(Json.G(d, "chemin")) ?? "")); break;
                case "bgsiConnexion": FenetreApp.OuvrirSite("https://bgsi.io/api/v1/auth/roblox/start?return_to=/"); break;
                case "recalerBandeau": Reg.OverlayPos = new Point(0, 0); if (!Test) Stockage.SauverReglages(Reg); if (Ov.Visible) Ov.Rafraichir(); break;
            }
        }

        static void Autotest()
        {
            if (Cat == null) return;
            new Thread(() =>
            {
                string j = Path.Combine(Stockage.Dossier, "autotest.log");
                List<object> lignes;
                try
                {
                    Bulle.Autotest.Lancer(j, 40);
                    lignes = File.ReadAllLines(j).Where(l => l.StartsWith("Pets reconnus") || l.StartsWith("Cases vides") || l.StartsWith("Grilles") || l.StartsWith("Temps")).Cast<object>().ToList();
                }
                catch (Exception ex) { lignes = new List<object> { "Échec : " + ex.Message }; }
                Diffuser("autotest", new Dictionary<string, object> { { "lignes", lignes } });
            }) { IsBackground = true }.Start();
        }

        static void ScannerInventaire()
        {
            var z = Reg.ZoneInventaire;
            if (z == null || !z.Valide) { Calibrer(true); return; }
            if (!Det.Pret) { Statut("La détection n'est pas encore prête."); return; }
            bool masquee = FenetreApp.Minimiser();
            var t = new System.Windows.Forms.Timer { Interval = masquee ? 450 : 50 };
            t.Tick += (s, e) =>
            {
                t.Stop(); t.Dispose();
                Pixels px;
                try { px = Pixels.Capture(z.Rect); }
                catch { FenetreApp.Restaurer(); return; }
                FenetreApp.Restaurer();
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    var res = AnalyserZone(z, px).Where(r => !r.Vide).ToList();
                    Retenir(res);
                    SurUI(() => Diffuser("scan", new Dictionary<string, object> { { "cases", res.Select(r => (object)Api.Case(r)).ToList() } }));
                });
            };
            t.Start();
        }

        // ---------- overlay et scan ----------

        static volatile bool arret, enPause;
        public static bool EnPause { get { return enPause; } }
        static readonly AutoResetEvent reveil = new AutoResetEvent(false);
        public static EtatTrade Dernier;
        static string dernierEnvoi;

        public static void Pause(bool p)
        {
            enPause = p;
            reveil.Set();
            if (Ov != null) Ov.Rafraichir();
            if (p && Marq != null) Marq.Effacer();
            SignalerDonnees();
        }

        public static bool OverlayVisible { get { return Ov != null && Ov.Visible; } }

        public static void BasculerOverlay()
        {
            if (Ov.Visible) { Ov.Masquer(); Marq.Effacer(); }
            else { Ov.Montrer(); reveil.Set(); }
            SignalerDonnees();
        }

        public static void ForcerScan() { Det.ViderCache(); reveil.Set(); }

        static void BoucleScan()
        {
            while (!arret)
            {
                reveil.WaitOne(Math.Max(150, Reg == null ? 500 : Reg.IntervalleScan));
                if (arret) return;
                try
                {
                    if (enPause || !OverlayVisible || !Det.Pret) continue;
                    var zd = Reg.ZoneDonne; var zr = Reg.ZoneRecoit;
                    if (zd == null || zr == null || !zd.Valide || !zr.Valide) continue;
                    var etat = Scanner(zd, zr);
                    Dernier = etat;
                    Surveiller(etat);
                    Retenir(etat.Toutes);
                    SurUI(() =>
                    {
                        Ov.Afficher(etat);
                        Marq.Afficher(etat);
                        // la web app ne reçoit le trade que s'il a changé
                        var j = Json.Compact(Api.Trade(etat));
                        string cle = j.Replace("\"ms\":" + Math.Round(etat.DureeMs), "");
                        if (cle != dernierEnvoi) { dernierEnvoi = cle; Srv.Diffuser("trade", Api.Trade(etat)); }
                    });
                }
                catch (Exception ex) { SurUI(() => Statut("Erreur de scan : " + ex.Message)); }
            }
        }

        public static List<ResultatCase> AnalyserZone(Zone z, Pixels px)
        {
            var cases = new List<Rectangle>();
            for (int l = 0; l < z.Lignes; l++)
                for (int c = 0; c < z.Colonnes; c++)
                {
                    var r = z.Case(c, l);
                    r.Offset(-z.Rect.X, -z.Rect.Y);
                    cases.Add(r);
                }
            var res = new ResultatCase[cases.Count];
            Parallel.For(0, cases.Count, i => { res[i] = Det.Analyser(px, cases[i]); });
            foreach (var r in res) r.Case.Offset(z.Rect.X, z.Rect.Y); // repasse en coordonnées écran
            return res.ToList();
        }

        static EtatTrade Scanner(Zone zd, Zone zr)
        {
            var t0 = DateTime.Now;
            var e = new EtatTrade();
            var union = Rectangle.Union(zd.Rect, zr.Rect);
            Pixels pd, pr;
            if ((long)union.Width * union.Height < 4L * ((long)zd.Rect.Width * zd.Rect.Height + (long)zr.Rect.Width * zr.Rect.Height))
            {
                var pu = Pixels.Capture(union);
                pd = pu.Sous(new Rectangle(zd.Rect.X - union.X, zd.Rect.Y - union.Y, zd.Rect.Width, zd.Rect.Height));
                pr = pu.Sous(new Rectangle(zr.Rect.X - union.X, zr.Rect.Y - union.Y, zr.Rect.Width, zr.Rect.Height));
            }
            else { pd = Pixels.Capture(zd.Rect); pr = Pixels.Capture(zr.Rect); }
            e.Donne = AnalyserZone(zd, pd);
            e.Recoit = AnalyserZone(zr, pr);
            Stabiliser("d", e.Donne);
            Stabiliser("r", e.Recoit);
            var pleines = e.Toutes.Where(r => !r.Vide).ToList();
            int douteuses = pleines.Count(r => r.Douteux(Reg.SeuilConfiance));
            e.Reconnu = pleines.Count == 0 || douteuses < Math.Max(2, pleines.Count * 0.7);
            e.DureeMs = (DateTime.Now - t0).TotalMilliseconds;
            return e;
        }

        // ---------- anti-arnaque : un pet retiré par l'autre joueur pendant le trade ----------

        static Dictionary<string, int> reference;
        static readonly Dictionary<string, int> absences = new Dictionary<string, int>();

        static Dictionary<string, int> Compter(IEnumerable<ResultatCase> l, bool sursSeulement)
        {
            var d = new Dictionary<string, int>();
            foreach (var r in l)
            {
                if (r.Vide || r.Nom == null || (sursSeulement && r.Douteux(Reg.SeuilConfiance))) continue;
                int q; if (!Quantites.TryGetValue(r.Empreinte, out q)) q = 1;
                string k = r.Nom + "|" + r.Variante;
                int n; d.TryGetValue(k, out n); d[k] = n + q;
            }
            return d;
        }

        static void Surveiller(EtatTrade e)
        {
            if (!e.Reconnu) return;
            if (!e.Toutes.Any(r => !r.Vide)) { reference = null; absences.Clear(); return; } // trade fermé ou vide
            var present = Compter(e.Recoit, false);
            if (reference == null) { reference = Compter(e.Recoit, true); return; }
            foreach (var kv in reference.ToList())
            {
                int n; present.TryGetValue(kv.Key, out n);
                if (n >= kv.Value) { absences.Remove(kv.Key); continue; }
                int a; absences.TryGetValue(kv.Key, out a);
                absences[kv.Key] = ++a;
                if (a < 2) continue; // confirmé sur deux scans : pas d'alerte sur un simple raté de lecture
                absences.Remove(kv.Key);
                reference[kv.Key] = n;
                var p = kv.Key.Split('|');
                string nom = (p[1] == "normal" ? "" : Variantes.Nom(p[1]) + " ") + p[0];
                SurUI(() =>
                {
                    Ov.Flash("Attention : l'autre joueur a retiré " + nom, true);
                    System.Media.SystemSounds.Exclamation.Play();
                    Diffuser("arnaque", new Dictionary<string, object> { { "nom", p[0] }, { "variante", p[1] } });
                });
            }
            foreach (var kv in Compter(e.Recoit, true))
            {
                int n; reference.TryGetValue(kv.Key, out n);
                if (kv.Value > n) reference[kv.Key] = kv.Value;
            }
        }

        // ---------- stabilité d'un scan à l'autre ----------

        static readonly Dictionary<string, List<ResultatCase>> passe = new Dictionary<string, List<ResultatCase>>();

        public static void OublierPasse() { lock (passe) passe.Clear(); }

        // Écart moyen entre deux aperçus 32×32 de case (0 = identiques)
        static double Ecart(Desc a, Desc b)
        {
            if (a == null || b == null) return 999;
            long s = 0;
            for (int i = 0; i < a.Rgb.Length; i++) s += Math.Abs(a.Rgb[i] - b.Rgb[i]);
            return s / (double)a.Rgb.Length;
        }

        // Une lecture douteuse est remplacée par une lecture sûre récente de la même case si l'image n'a pas changé.
        static void Stabiliser(string cote, List<ResultatCase> l)
        {
            lock (passe)
            {
                for (int i = 0; i < l.Count; i++)
                {
                    string cle = cote + i;
                    List<ResultatCase> h;
                    if (!passe.TryGetValue(cle, out h)) passe[cle] = h = new List<ResultatCase>();
                    var r = l[i];
                    if (!r.Corrige && !r.Vide && r.Confiance < 0.8)
                    {
                        var mieux = h.Where(x => !x.Vide && x.Nom != null && x.Confiance > r.Confiance + 0.1 && Ecart(x.Apercu, r.Apercu) < 16)
                                     .OrderByDescending(x => x.Confiance).FirstOrDefault();
                        if (mieux != null)
                        {
                            var c = r.MemberwiseCloneDeep();
                            c.Nom = mieux.Nom; c.Variante = mieux.Variante; c.Confiance = mieux.Confiance; c.Top = mieux.Top;
                            l[i] = r = c;
                        }
                    }
                    h.Add(r);
                    if (h.Count > 3) h.RemoveAt(0);
                }
            }
        }

        public static List<Ligne> Lignes(IEnumerable<ResultatCase> cases)
        {
            var l = new List<Ligne>();
            foreach (var r in cases)
            {
                if (r.Vide || r.Nom == null) continue;
                int q;
                if (!Quantites.TryGetValue(r.Empreinte, out q)) q = 1;
                l.Add(new Ligne { Nom = r.Nom, Variante = r.Variante, Quantite = q, Confiance = r.Confiance });
            }
            return l;
        }

        public static Bilan BilanDe(EtatTrade e)
        {
            return Bilan.Calculer(Cat, Lignes(e.Donne), Lignes(e.Recoit), Reg.PonderationDemande);
        }

        public static void EnregistrerTradeEnCours()
        {
            var e = Dernier;
            if (e == null || Cat == null) return;
            var d = Lignes(e.Donne); var r = Lignes(e.Recoit);
            if (d.Count == 0 && r.Count == 0) return;
            Enregistrer(d, r, "overlay");
            if (Ov != null) Ov.Flash("Trade enregistré");
        }

        public static void Enregistrer(List<Ligne> d, List<Ligne> r, string note)
        {
            var b = Bilan.Calculer(Cat, d, r, false);
            Historique.Insert(0, new TradeEnregistre
            {
                Date = DateTime.Now,
                Donne = d.Select(x => x.Copie()).ToList(),
                Recoit = r.Select(x => x.Copie()).ToList(),
                TotalDonne = b.Donne, TotalRecoit = b.Recoit, Note = note
            });
            if (!Test) Stockage.SauverHistorique(Historique);
            SignalerDonnees();
        }

        // Clic sur un pet de l'overlay : la web app ouvre la fenêtre de correction.
        public static void DemanderCorrection(string id)
        {
            if (FenetreApp.Ouverte)
            {
                Diffuser("corriger", new Dictionary<string, object> { { "id", id } });
                FenetreApp.Restaurer();
            }
            else OuvrirApp("corriger=" + id);
        }

        // ---------- calibrage ----------

        public static void Calibrer(bool inventaire)
        {
            bool ov = Ov.Visible;
            bool appli = FenetreApp.Minimiser();
            Ov.Masquer(true); Marq.Effacer();
            var t = new System.Windows.Forms.Timer { Interval = 450 };
            t.Tick += (s, e) =>
            {
                t.Stop(); t.Dispose();
                var etapes = inventaire
                    ? new[] { "Tracez un rectangle autour des cases de votre inventaire" }
                    : new[] { "Tracez un rectangle autour de VOS cases (ce que vous donnez)", "Tracez un rectangle autour des cases de L'AUTRE joueur (ce que vous recevez)" };
                var anciennes = inventaire ? new[] { Reg.ZoneInventaire } : new[] { Reg.ZoneDonne, Reg.ZoneRecoit };
                using (var cal = new Calibrage(etapes, anciennes))
                {
                    if (cal.ShowDialog() == DialogResult.OK)
                    {
                        if (inventaire) Reg.ZoneInventaire = cal.Zones[0];
                        else { Reg.ZoneDonne = cal.Zones[0]; Reg.ZoneRecoit = cal.Zones[1]; }
                        if (!Test) Stockage.SauverReglages(Reg);
                        Det.ViderCache();
                        OublierPasse();
                        SignalerDonnees();
                    }
                }
                if (ov || !inventaire) { Ov.Montrer(); reveil.Set(); }
                if (appli) FenetreApp.Restaurer();
                if (inventaire && appli) Diffuser("aller", "inventaire");
            };
            t.Start();
        }
    }

    // Raccourcis clavier globaux : Ctrl+Maj+touche
    class Raccourcis : NativeWindow, IDisposable
    {
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
        readonly Dictionary<int, Action> actions = new Dictionary<int, Action>();
        public int Nombre { get { return actions.Count; } }

        public Raccourcis() { CreateHandle(new CreateParams()); }

        public void Ajouter(int id, Keys k, Action a)
        {
            if (RegisterHotKey(Handle, id, 0x0002 | 0x0004 | 0x4000, (uint)k)) actions[id] = a;
        }

        protected override void WndProc(ref Message m)
        {
            Action a;
            if (m.Msg == 0x0312 && actions.TryGetValue(m.WParam.ToInt32(), out a)) a();
            base.WndProc(ref m);
        }

        public void Dispose()
        {
            foreach (var id in actions.Keys) UnregisterHotKey(Handle, id);
            DestroyHandle();
        }
    }
}
