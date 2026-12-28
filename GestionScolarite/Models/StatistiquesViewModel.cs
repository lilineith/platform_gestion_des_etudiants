namespace GestionScolarite.Models;

public sealed class StatistiquesViewModel
{
    // Filtres
    public string Annee { get; set; } = "";
    public List<string> Annees { get; set; } = new();
    public int? FiliereId { get; set; }
    public int? ModuleId { get; set; }
    public List<FiliereOption> Filieres { get; set; } = new();
    public List<ModuleOption> Modules { get; set; } = new();

    // Indicateurs globaux (selon filtres)
    public int TotalInscriptions { get; set; }
    public int NotesSaisies { get; set; }
    public int NotesManquantes { get; set; }
    public string MoyenneGlobale { get; set; } = "—";
    public int AbsencesP { get; set; }
    public int AbsencesA { get; set; }
    public int AbsencesJ { get; set; }

    // Agrégats
    public List<StatFiliere> ParFiliere { get; set; } = new();
    public List<StatModule> ParModule { get; set; } = new();
}

public sealed class FiliereOption
{
    public int FiliereId { get; set; }
    public string Nom { get; set; } = "";
}

public sealed class ModuleOption
{
    public int ModuleId { get; set; }
    public string Intitule { get; set; } = "";
    public int FiliereId { get; set; }
}

public sealed class StatFiliere
{
    public int FiliereId { get; set; }
    public string FiliereNom { get; set; } = "";
    public int Inscriptions { get; set; }
    public int NotesSaisies { get; set; }
    public int NotesManquantes { get; set; }
    public string Moyenne { get; set; } = "—";
    public int AbsencesA { get; set; }
    public int AbsencesJ { get; set; }
}

public sealed class StatModule
{
    public int ModuleId { get; set; }
    public string ModuleIntitule { get; set; } = "";
    public string FiliereNom { get; set; } = "";
    public decimal Coefficient { get; set; }
    public int Inscriptions { get; set; }
    public int NotesSaisies { get; set; }
    public int NotesManquantes { get; set; }
    public string Moyenne { get; set; } = "—";
    public int PresencesP { get; set; }
    public int AbsencesA { get; set; }
    public int AbsencesJ { get; set; }
}