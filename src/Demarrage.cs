// Lancement automatique avec Windows (clé « Run » de l'utilisateur, sans droits administrateur).
using System;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Bulle
{
    static class Demarrage
    {
        const string Cle = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string Nom = "Bulle";

        static string Commande { get { return "\"" + Application.ExecutablePath + "\" --fond"; } }

        public static bool Actif
        {
            get
            {
                try { using (var k = Registry.CurrentUser.OpenSubKey(Cle)) return k != null && k.GetValue(Nom) != null; }
                catch { return false; }
            }
        }

        public static void Definir(bool actif)
        {
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(Cle))
                {
                    if (actif) k.SetValue(Nom, Commande);
                    else if (k.GetValue(Nom) != null) k.DeleteValue(Nom);
                }
            }
            catch { }
        }
    }
}
