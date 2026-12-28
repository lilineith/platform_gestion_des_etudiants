namespace GestionScolarite.Models;

public class MonDossierViewModel
{
    public string Nom { get; set; } = "";
    public string Annee { get; set; } = "";
    public List<string> Annees { get; set; } = new();
    public string MoyenneTexte { get; set; } = "—";
    public List<LigneDossierViewModel> Lignes { get; set; } = new();
    public List<AbsenceViewModel> Absences { get; set; } = new();
}

public class LigneDossierViewModel
{
    public string ModuleIntitule { get; set; } = "";
    public decimal Coefficient { get; set; }
    public string ControleTexte { get; set; } = "—";
    public string ExamenTexte { get; set; } = "—";
    public string RattrapageTexte { get; set; } = "—";
    public string NoteTexte { get; set; } = "—";
    public string Statut { get; set; } = "";
}

public class AbsenceViewModel
{
    public DateTime Seance { get; set; }
    public string Etat { get; set; } = "";
}