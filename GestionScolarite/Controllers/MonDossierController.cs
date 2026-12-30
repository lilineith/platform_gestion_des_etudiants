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

[Authorize(Roles = "Etudiant")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class MonDossierController(ScolariteContext db, UserManager<ApplicationUser> users,
    TranslationService textes) : Controller
{
    private async Task<(MonDossierViewModel? ViewModel, IActionResult? Error)> ChargerDossierAsync(string? annee)
    {
        var compte = await users.GetUserAsync(User);
        if (compte == null || !compte.EstActif || !await users.IsInRoleAsync(compte, "Etudiant"))
            return (null, Forbid());

        var fiche = await db.Etudiants.AsNoTracking().SingleOrDefaultAsync(e => e.UserId == compte.Id);
        if (fiche == null) return (null, Forbid());

        var inscriptions = db.InscriptionModules.AsNoTracking().Where(i => i.EtudiantId == fiche.EtudiantId);
        var annees = await inscriptions.Select(i => i.AnneeUniversitaire).Distinct().OrderByDescending(a => a).ToListAsync();
        annee ??= annees.Contains(InscriptionService.Annee) ? InscriptionService.Annee :
            annees.FirstOrDefault() ?? InscriptionService.Annee;

        if (annees.Count > 0 && !annees.Contains(annee)) return (null, BadRequest());

        var lignes = await inscriptions.Where(i => i.AnneeUniversitaire == annee)
            .Include(i => i.Module).ThenInclude(m => m.Filiere).OrderBy(i => i.ModuleId).ToListAsync();
        await textes.TraduireModulesAsync(lignes.Select(i => i.Module).ToList());

        var ids = lignes.Select(i => i.InscriptionId).ToList();
        var notes = await db.EvaluationsSuivi.AsNoTracking().Where(n => ids.Contains(n.InscriptionId))
            .ToDictionaryAsync(n => n.InscriptionId);

        var presencesBrutes = await db.PresencesSuivi.AsNoTracking()
            .Where(a => ids.Contains(a.InscriptionId) && (a.Etat == "A" || a.Etat == "J"))
            .OrderByDescending(a => a.Seance)
            .ToListAsync();

        var moduleParInscription = lignes.ToDictionary(l => l.InscriptionId, l => l.Module.Intitule);

        var moyenne = ResultatsScolaires.CalculerMoyenne(
            lignes.Select(i => (i.Note, (decimal)i.Module.Coefficient)));

        var moyenneTexte = moyenne.CoefficientInvalide ? "Coefficient invalide" :
            (moyenne.Moyenne.HasValue ? moyenne.Moyenne.Value.ToString("0.00", CultureInfo.InvariantCulture) : "—") +
            $" ({moyenne.ModulesNotes}/{moyenne.ModulesTotal})";

        var viewModel = new MonDossierViewModel
        {
            Nom = $"{fiche.Prenom} {fiche.Nom}",
            Annee = annee,
            Annees = annees,
            MoyenneTexte = moyenneTexte,
            Lignes = lignes.Select(l =>
            {
                var n = notes.GetValueOrDefault(l.InscriptionId);
                return new LigneDossierViewModel
                {
                    ModuleIntitule = l.Module.Intitule,
                    Coefficient = l.Module.Coefficient,
                    ControleTexte = FormatNote(n?.Controle),
                    ExamenTexte = FormatNote(n?.Examen),
                    RattrapageTexte = FormatNote(n?.Rattrapage),
                    NoteTexte = FormatNote(l.Note),
                    Statut = l.Statut ?? ""
                };
            }).ToList(),
            Absences = presencesBrutes.Select(a => new AbsenceViewModel
            {
                ModuleIntitule = moduleParInscription.GetValueOrDefault(a.InscriptionId, ""),
                Seance = a.Seance,
                Etat = a.Etat
            }).ToList()
        };

        return (viewModel, null);
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? annee)
    {
        var (vm, error) = await ChargerDossierAsync(annee);
        if (error != null) return error;
        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> Absences(string? annee = null)
    {
        var compte = await users.GetUserAsync(User);
        if (compte == null || !compte.EstActif || !await users.IsInRoleAsync(compte, "Etudiant"))
            return Forbid();

        var fiche = await db.Etudiants.AsNoTracking().SingleOrDefaultAsync(e => e.UserId == compte.Id);
        if (fiche == null) return Forbid();

        var inscriptions = db.InscriptionModules.AsNoTracking().Where(i => i.EtudiantId == fiche.EtudiantId);
        var annees = await inscriptions.Select(i => i.AnneeUniversitaire).Distinct().OrderByDescending(a => a).ToListAsync();

        annee ??= annees.Contains(InscriptionService.Annee) ? InscriptionService.Annee :
            annees.FirstOrDefault() ?? InscriptionService.Annee;

        if (annees.Count > 0 && !annees.Contains(annee))
            annee = annees.First();

        var lignes = await inscriptions.Where(i => i.AnneeUniversitaire == annee)
            .Include(i => i.Module).ThenInclude(m => m.Filiere).ToListAsync();
        await textes.TraduireModulesAsync(lignes.Select(i => i.Module).ToList());

        var ids = lignes.Select(i => i.InscriptionId).ToList();
        var moduleParInscription = lignes.ToDictionary(l => l.InscriptionId, l => l.Module.Intitule);

        var presences = ids.Count == 0
            ? new List<SuiviPresence>()
            : await db.PresencesSuivi.AsNoTracking()
                .Where(a => ids.Contains(a.InscriptionId) && (a.Etat == "A" || a.Etat == "J"))
                .OrderByDescending(a => a.Seance)
                .ToListAsync();

        var vm = new MesAbsencesViewModel
        {
            Nom = $"{fiche.Prenom} {fiche.Nom}",
            Annee = annee,
            Annees = annees,
            Absences = presences.Select(a => new AbsenceViewModel
            {
                ModuleIntitule = moduleParInscription.GetValueOrDefault(a.InscriptionId, ""),
                Seance = a.Seance,
                Etat = a.Etat
            }).ToList()
        };

        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> Bulletin(string? annee)
    {
        var (vm, error) = await ChargerDossierAsync(annee);
        if (error != null) return error;

        var pdf = GenererBulletinPdf(vm!);
        var nomFichier = $"Bulletin_{vm!.Nom.Replace(' ', '_')}_{vm.Annee}.pdf";
        return File(pdf, "application/pdf", nomFichier);
    }

    private static string FormatNote(decimal? v) =>
        v.HasValue ? v.Value.ToString("0.00", CultureInfo.InvariantCulture) : "—";

    private static IContainer CellStyle(IContainer container) =>
        container.BorderBottom(1).BorderColor(Colors.Grey.Lighten2).PaddingVertical(4).PaddingHorizontal(2);

    private static byte[] GenererBulletinPdf(MonDossierViewModel vm)
    {
        QuestPDF.Settings.License = LicenseType.Community;

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(30);
                page.DefaultTextStyle(x => x.FontSize(10).FontFamily("Lato"));

                page.Header().Column(col =>
                {
                    col.Item().AlignCenter().Text("Bulletin scolaire").FontSize(18).Bold();
                    col.Item().AlignCenter().Text($"Étudiant : {vm.Nom} — Année : {vm.Annee}").FontSize(11);
                    col.Item().PaddingBottom(8).AlignCenter()
                        .Text($"Moyenne pondérée : {vm.MoyenneTexte}").FontSize(11).Bold();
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

                        foreach (var ligne in vm.Lignes)
                        {
                            table.Cell().Element(CellStyle).Text(ligne.ModuleIntitule);
                            table.Cell().Element(CellStyle).AlignCenter().Text(ligne.Coefficient.ToString());
                            table.Cell().Element(CellStyle).AlignCenter().Text(ligne.ControleTexte);
                            table.Cell().Element(CellStyle).AlignCenter().Text(ligne.ExamenTexte);
                            table.Cell().Element(CellStyle).AlignCenter().Text(ligne.RattrapageTexte);
                            table.Cell().Element(CellStyle).AlignCenter().Text(ligne.NoteTexte).Bold();
                            table.Cell().Element(CellStyle).AlignCenter().Text(ligne.Statut);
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