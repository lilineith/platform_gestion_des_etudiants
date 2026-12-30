using System.Globalization;

namespace GestionScolarite.Services;

public static class Textes
{
    public static string T(string fr, string en, string ar) =>
        CultureInfo.CurrentUICulture.TwoLetterISOLanguageName switch
        {
            "en" => en,
            "ar" => ar,
            _ => fr
        };
}