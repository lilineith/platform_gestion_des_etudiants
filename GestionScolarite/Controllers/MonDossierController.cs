using System.Globalization;
using GestionScolarite.Data;
using GestionScolarite.Models;
using GestionScolarite.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace GestionScolarite.Controllers;

public sealed class DossierPersonnel
{
    public string Nom { get; init; } = "";
    public string Annee { get; init; } = "";
    public List<string> Annees { get; init; } = [];
    public List<InscriptionModule> Lignes { get; init; } = [];
    public Dictionary<int,SuiviEvaluation> Notes { get; init; } = [];
    public List<SuiviPresence> Absences { get; init; } = [];
    public MoyenneResultat Moyenne { get; init; } = new(null, 0, 0, false);
}

[Authorize(Roles="Etudiant")]
[ResponseCache(NoStore=true, Location=ResponseCacheLocation.None)]
public class MonDossierController(ScolariteContext db,UserManager<ApplicationUser> users,
    TranslationService textes) : Controller
{
    private async Task<(DossierPersonnel? Dossier, IActionResult? Error)> ChargerDossierAsync(string? annee)
    {
        var compte=await users.GetUserAsync(User);
        if (compte == null || !compte.EstActif || !await users.IsInRoleAsync(compte,"Etudiant"))
            return (null, Forbid());

        var fiche=await db.Etudiants.AsNoTracking().SingleOrDefaultAsync(e=>e.UserId==compte.Id);
        if (fiche==null) return (null, Forbid());

        var inscriptions=db.InscriptionModules.AsNoTracking().Where(i=>i.EtudiantId==fiche.EtudiantId);
        var annees=await inscriptions.Select(i=>i.AnneeUniversitaire).Distinct().OrderByDescending(a=>a).ToListAsync();
        annee ??= annees.Contains(InscriptionService.Annee) ? InscriptionService.Annee :
            annees.FirstOrDefault() ?? InscriptionService.Annee;

        if (annees.Count>0 && !annees.Contains(annee)) return (null, BadRequest());

        var lignes=await inscriptions.Where(i=>i.AnneeUniversitaire==annee)
            .Include(i=>i.Module).ThenInclude(m=>m.Filiere).OrderBy(i=>i.ModuleId).ToListAsync();
        await textes.TraduireModulesAsync(lignes.Select(i=>i.Module).ToList());

        var ids=lignes.Select(i=>i.InscriptionId).ToList();
        var moyenne = ResultatsScolaires.CalculerMoyenne(
            lignes.Select(i => (i.Note, (decimal)i.Module.Coefficient)));

        var dossier=new DossierPersonnel {
            Nom=fiche.Prenom+" "+fiche.Nom,
            Annee=annee,
            Annees=annees,
            Lignes=lignes,
            Notes=await db.EvaluationsSuivi.AsNoTracking().Where(n=>ids.Contains(n.InscriptionId))
                .ToDictionaryAsync(n=>n.InscriptionId),
            Absences=await db.PresencesSuivi.AsNoTracking().Where(a=>ids.Contains(a.InscriptionId)
                && (a.Etat=="A" || a.Etat=="J")).OrderByDescending(a=>a.Seance).ToListAsync(),
            Moyenne = moyenne
        };
        return (dossier, null);
    }

    // Seul le compte authentifié détermine la fiche consultable.
    [HttpGet]
    public async Task<IActionResult> Index(string? annee)
    {
        var (dossier, error) = await ChargerDossierAsync(annee);
        if (error != null) return error;
        return View(dossier);
    }

    // ÉTAPE 45 : bulletin PDF du dossier personnel.
    [HttpGet]
    public async Task<IActionResult> Bulletin(string? annee)
    {
        var (dossier, error) = await ChargerDossierAsync(annee);
        if (error != null) return error;

        var pdf = GenererBulletinPdf(dossier!);
        var nomFichier = $"Bulletin_{dossier!.Nom.Replace(' ', '_')}_{dossier.Annee}.pdf";
        return File(pdf, "application/pdf", nomFichier);
    }

    private static string F(decimal? v) =>
        v.HasValue ? v.Value.ToString("0.00", CultureInfo.InvariantCulture) : "—";

    private static string MoyenneTexte(MoyenneResultat r)
    {
        if (r.CoefficientInvalide) return "Coefficient invalide";
        var m = r.Moyenne.HasValue
            ? r.Moyenne.Value.ToString("0.00", CultureInfo.InvariantCulture)
            : "—";
        return $"{m} ({r.ModulesNotes}/{r.ModulesTotal})";
    }

    private static IContainer CellStyle(IContainer container) =>
        container.BorderBottom(1).BorderColor(Colors.Grey.Lighten2).PaddingVertical(4).PaddingHorizontal(2);

    private static byte[] GenererBulletinPdf(DossierPersonnel dossier)
    {
        QuestPDF.Settings.License = LicenseType.Community;

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(30);
                page.DefaultTextStyle(x => x.FontSize(10).FontFamily("Arial"));

                page.Header().Column(col =>
                {
                    col.Item().AlignCenter().Text("Bulletin scolaire").FontSize(18).Bold();
                    col.Item().AlignCenter().Text($"Étudiant : {dossier.Nom} — Année : {dossier.Annee}").FontSize(11);
                    col.Item().PaddingBottom(8).AlignCenter()
                        .Text($"Moyenne pondérée : {MoyenneTexte(dossier.Moyenne)}").FontSize(11).Bold();
                });

                page.Content().Column(col =>
                {
                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn(3);
                            columns.RelativeColumn(1);
                            columns.RelativeColumn(1);
                            columns.RelativeColumn(1);
                            columns.RelativeColumn(1);
                            columns.RelativeColumn(1);
                            columns.RelativeColumn(1.5f);
                        });

                        table.Header(header =>
                        {
                            header.Cell().Element(CellStyle).Text("Module").Bold();
                            header.Cell().Element(CellStyle).AlignCenter().Text("Coef.").Bold();
                            header.Cell().Element(CellStyle).AlignCenter().Text("Contrôle").Bold();
                            header.Cell().Element(CellStyle).AlignCenter().Text("Examen").Bold();
                            header.Cell().Element(CellStyle).AlignCenter().Text("Rattrapage").Bold();
                            header.Cell().Element(CellStyle).AlignCenter().Text("Note").Bold();
                            header.Cell().Element(CellStyle).AlignCenter().Text("Statut").Bold();
                        });

                        foreach (var ligne in dossier.Lignes)
                        {
                            var n = dossier.Notes.GetValueOrDefault(ligne.InscriptionId);

                            table.Cell().Element(CellStyle).Text(ligne.Module.Nom);
                            table.Cell().Element(CellStyle).AlignCenter().Text(ligne.Module.Coefficient.ToString());
                            table.Cell().Element(CellStyle).AlignCenter().Text(F(n?.Controle));
                            table.Cell().Element(CellStyle).AlignCenter().Text(F(n?.Examen));
                            table.Cell().Element(CellStyle).AlignCenter().Text(F(n?.Rattrapage));
                            table.Cell().Element(CellStyle).AlignCenter().Text(F(ligne.Note)).Bold();
                            table.Cell().Element(CellStyle).AlignCenter().Text(ligne.Statut ?? "");
                        }
                    });
                });

                page.Footer().AlignCenter().Text(x =>
                {
                    x.Span("Généré le ");
                    x.Span(DateTime.Now.ToString("g", CultureInfo.CurrentCulture));
                });
            });
        }).GeneratePdf();
    }
}