namespace GestionScolarite.Services;

public sealed record MoyenneResultat(
    decimal? Moyenne,
    int ModulesNotes,
    int ModulesTotal,
    bool CoefficientInvalide);

public static class ResultatsScolaires
{
    // 40 % contrôle + 60 % examen (ou rattrapage s'il remplace l'examen).
    public static decimal CalculerNoteFinale(decimal controle, decimal examen, decimal? rattrapage = null)
        => Math.Round(0.40m * controle + 0.60m * (rattrapage ?? examen), 2, MidpointRounding.AwayFromZero);

    public static MoyenneResultat CalculerMoyenne(IEnumerable<(decimal? Note, decimal Coefficient)> lignes)
    {
        var liste = lignes.ToList();
        var notes = liste.Where(x => x.Note.HasValue).ToList();

        if (notes.Any(x => x.Coefficient <= 0))
            return new MoyenneResultat(null, notes.Count, liste.Count, true);

        var totalCoef = notes.Sum(x => x.Coefficient);
        if (totalCoef == 0)
            return new MoyenneResultat(null, notes.Count, liste.Count, false);

        var moyenne = Math.Round(
            notes.Sum(x => x.Note!.Value * x.Coefficient) / totalCoef,
            2,
            MidpointRounding.AwayFromZero);

        return new MoyenneResultat(moyenne, notes.Count, liste.Count, false);
    }
}