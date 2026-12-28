using System.Globalization;
using GestionScolarite.Services;

namespace GestionScolarite.Models;

public sealed class HomeDashboardViewModel
{
    public string Role { get; init; } = "";
    public string DisplayName { get; init; } = "";

    // Admin
    public int? TotalEtudiants { get; init; }
    public int? TotalEnseignants { get; init; }
    public int? TotalFilieres { get; init; }
    public int? TotalModules { get; init; }
    public int? InscriptionsAnnee { get; init; }
    public int? ModulesNotesAnnee { get; init; }
    public int? AbsencesNonJustifieesAnnee { get; init; }

    // Enseignant
    public int? MesModulesAffectes { get; init; }
    public int? MesEtudiantsSuivis { get; init; }

    // Étudiant
    public string? FiliereNom { get; init; }
    public string? AnneeScolaire { get; init; }
    public int? MesModulesAnnee { get; init; }
    public MoyenneResultat? MaMoyenne { get; init; }
    public int? MesAbsencesNonJustifiees { get; init; }
    public int? MesAbsencesJustifiees { get; init; }

    public string MaMoyenneTexte
    {
        get
        {
            if (MaMoyenne == null) return "—";
            if (MaMoyenne.CoefficientInvalide) return "Coefficient invalide";

            var m = MaMoyenne.Moyenne.HasValue
                ? MaMoyenne.Moyenne.Value.ToString("0.00", CultureInfo.InvariantCulture)
                : "—";

            return $"{m} ({MaMoyenne.ModulesNotes}/{MaMoyenne.ModulesTotal})";
        }
    }
}