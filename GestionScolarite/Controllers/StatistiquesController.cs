using System.Globalization;
using GestionScolarite.Data;
using GestionScolarite.Models;
using GestionScolarite.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GestionScolarite.Controllers;

[Authorize(Roles = "Admin")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class StatistiquesController(
    ScolariteContext db,
    UserManager<ApplicationUser> users,
    RoleManager<IdentityRole> roles) : Controller
{
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> GenererDonneesTest([FromForm] string? returnUrl)
    {
        var (created, message) = await TestDataSeeder.SeedAsync(db, users, roles, force: true);
        TempData[created ? "SeedMessage" : "SeedError"] = message;

        if (Url.IsLocalUrl(returnUrl)) return LocalRedirect(returnUrl!);
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? annee, int? filiereId, int? moduleId)
    {
        if (!string.IsNullOrWhiteSpace(TestDataSeeder.LastStatus))
        {
            ViewData["SeedStatus"] = TestDataSeeder.LastStatus;
            TestDataSeeder.LastStatus = "";
        }

        var annees = await db.InscriptionModules.AsNoTracking()
            .Select(i => i.AnneeUniversitaire).Distinct().OrderByDescending(a => a).ToListAsync();

        if (annees.Count == 0) annees.Add(InscriptionService.Annee);

        annee ??= annees.Contains(InscriptionService.Annee) ? InscriptionService.Annee : annees.First();

        var filieres = await db.Filieres.AsNoTracking()
            .OrderBy(f => f.Nom)
            .Select(f => new FiliereOption { FiliereId = f.FiliereId, Nom = f.Nom })
            .ToListAsync();

        var modulesQuery = db.Modules.AsNoTracking().AsQueryable();
        if (filiereId.HasValue) modulesQuery = modulesQuery.Where(m => m.FiliereId == filiereId.Value);

        var modules = await modulesQuery.OrderBy(m => m.Intitule)
            .Select(m => new ModuleOption { ModuleId = m.ModuleId, Intitule = m.Intitule, FiliereId = m.FiliereId })
            .ToListAsync();

        var query = db.InscriptionModules.AsNoTracking()
            .Include(i => i.Module).ThenInclude(m => m.Filiere)
            .Where(i => i.AnneeUniversitaire == annee);

        if (filiereId.HasValue) query = query.Where(i => i.Module.FiliereId == filiereId.Value);
        if (moduleId.HasValue) query = query.Where(i => i.ModuleId == moduleId.Value);

        var lignes = await query.ToListAsync();
        var ids = lignes.Select(l => l.InscriptionId).ToList();

        var presences = ids.Count == 0
            ? new List<SuiviPresence>()
            : await db.PresencesSuivi.AsNoTracking().Where(p => ids.Contains(p.InscriptionId)).ToListAsync();

        var moyenneGlobale = ResultatsScolaires.CalculerMoyenne(
            lignes.Select(l => (l.Note, (decimal)l.Module.Coefficient)));

        var vm = new StatistiquesViewModel
        {
            Annee = annee,
            Annees = annees,
            FiliereId = filiereId,
            ModuleId = moduleId,
            Filieres = filieres,
            Modules = modules,
            TotalInscriptions = lignes.Count,
            NotesSaisies = lignes.Count(l => l.Note.HasValue),
            NotesManquantes = lignes.Count(l => !l.Note.HasValue),
            MoyenneGlobale = FormatMoyenne(moyenneGlobale),
            AbsencesP = presences.Count(p => p.Etat == "P"),
            AbsencesA = presences.Count(p => p.Etat == "A"),
            AbsencesJ = presences.Count(p => p.Etat == "J")
        };

        vm.ParFiliere = lignes
            .GroupBy(l => l.Module.FiliereId)
            .Select(g =>
            {
                var list = g.ToList();
                var gIds = list.Select(x => x.InscriptionId).ToHashSet();
                var gPres = presences.Where(p => gIds.Contains(p.InscriptionId)).ToList();
                var moy = ResultatsScolaires.CalculerMoyenne(
                    list.Select(x => (x.Note, (decimal)x.Module.Coefficient)));

                return new StatFiliere
                {
                    FiliereId = g.Key,
                    FiliereNom = list.First().Module.Filiere?.Nom ?? $"Filière {g.Key}",
                    Inscriptions = list.Count,
                    NotesSaisies = list.Count(x => x.Note.HasValue),
                    NotesManquantes = list.Count(x => !x.Note.HasValue),
                    Moyenne = FormatMoyenne(moy),
                    AbsencesA = gPres.Count(p => p.Etat == "A"),
                    AbsencesJ = gPres.Count(p => p.Etat == "J")
                };
            })
            .OrderBy(x => x.FiliereNom).ToList();

        vm.ParModule = lignes
            .GroupBy(l => l.ModuleId)
            .Select(g =>
            {
                var list = g.ToList();
                var gIds = list.Select(x => x.InscriptionId).ToHashSet();
                var gPres = presences.Where(p => gIds.Contains(p.InscriptionId)).ToList();
                var moy = ResultatsScolaires.CalculerMoyenne(
                    list.Select(x => (x.Note, (decimal)x.Module.Coefficient)));
                var m = list.First().Module;
                return new StatModule
                {
                    ModuleId = m.ModuleId,
                    ModuleIntitule = m.Intitule,
                    FiliereNom = m.Filiere?.Nom ?? "",
                    Coefficient = m.Coefficient,
                    Inscriptions = list.Count,
                    NotesSaisies = list.Count(x => x.Note.HasValue),
                    NotesManquantes = list.Count(x => !x.Note.HasValue),
                    Moyenne = FormatMoyenne(moy),
                    PresencesP = gPres.Count(p => p.Etat == "P"),
                    AbsencesA = gPres.Count(p => p.Etat == "A"),
                    AbsencesJ = gPres.Count(p => p.Etat == "J")
                };
            })
            .OrderBy(x => x.FiliereNom).ThenBy(x => x.ModuleIntitule).ToList();

        return View(vm);
    }

    private static string FormatMoyenne(MoyenneResultat r)
    {
        if (r.CoefficientInvalide) return "Coefficient invalide";
        var m = r.Moyenne.HasValue ? r.Moyenne.Value.ToString("0.00", CultureInfo.InvariantCulture) : "—";
        return $"{m} ({r.ModulesNotes}/{r.ModulesTotal})";
    }
}