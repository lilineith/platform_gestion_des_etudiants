using GestionScolarite.Data;
using GestionScolarite.Models;
using GestionScolarite.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GestionScolarite.Controllers;

public class HomeController(
    ScolariteContext db,
    UserManager<ApplicationUser> users,
    RoleManager<IdentityRole> roles) : Controller
{
    public async Task<IActionResult> Index()
    {
        if (User.Identity?.IsAuthenticated != true)
            return View(new HomeDashboardViewModel());

        var compte = await users.GetUserAsync(User);
        if (compte == null || !compte.EstActif)
            return View(new HomeDashboardViewModel());

        if (User.IsInRole("Admin"))
        {
            bool needSeed = !await db.Etudiants.AnyAsync() || !await db.InscriptionModules.AnyAsync();
            if (needSeed)
            {
                var (_, msg) = await TestDataSeeder.SeedAsync(db, users, roles, force: true);
                ViewData["AutoSeed"] = msg;
            }
        }

        if (!string.IsNullOrWhiteSpace(TestDataSeeder.LastStatus))
        {
            ViewData["SeedStatus"] = TestDataSeeder.LastStatus;
            TestDataSeeder.LastStatus = "";
        }

        var annee = InscriptionService.Annee;
        var nom = $"{compte.Prenom} {compte.Nom}".Trim();

        if (User.IsInRole("Admin"))
        {
            var inscriptionsAnnee = await db.InscriptionModules.AsNoTracking()
                .Where(i => i.AnneeUniversitaire == annee)
                .Select(i => i.InscriptionId)
                .ToListAsync();

            int presP = 0, absA = 0, absJ = 0;
            if (inscriptionsAnnee.Count > 0)
            {
                var etats = await db.PresencesSuivi.AsNoTracking()
                    .Where(p => inscriptionsAnnee.Contains(p.InscriptionId))
                    .GroupBy(p => p.Etat)
                    .Select(g => new { Etat = g.Key, Count = g.Count() })
                    .ToListAsync();

                presP = etats.FirstOrDefault(x => x.Etat == "P")?.Count ?? 0;
                absA = etats.FirstOrDefault(x => x.Etat == "A")?.Count ?? 0;
                absJ = etats.FirstOrDefault(x => x.Etat == "J")?.Count ?? 0;
            }

            var modulesNotes = await db.InscriptionModules.AsNoTracking()
                .CountAsync(i => i.AnneeUniversitaire == annee && i.Note != null);

            decimal taux = inscriptionsAnnee.Count == 0
                ? 0
                : Math.Round(100m * modulesNotes / inscriptionsAnnee.Count, 0);

            return View(new HomeDashboardViewModel
            {
                Role = "Admin",
                DisplayName = nom,
                AnneeScolaire = annee,
                TotalEtudiants = await db.Etudiants.CountAsync(),
                TotalEnseignants = await db.Enseignants.CountAsync(),
                TotalFilieres = await db.Filieres.CountAsync(),
                TotalModules = await db.Modules.CountAsync(),
                InscriptionsAnnee = inscriptionsAnnee.Count,
                ModulesNotesAnnee = modulesNotes,
                AbsencesNonJustifieesAnnee = absA,
                AbsencesJustifieesAnnee = absJ,
                PresencesAnnee = presP,
                TauxEvaluation = taux
            });
        }

        if (User.IsInRole("Enseignant"))
        {
            var enseignant = await db.Enseignants.AsNoTracking()
                .Include(e => e.EnseignantModules)
                .FirstOrDefaultAsync(e => e.UserId == compte.Id);

            int nbModules = 0, nbEtudiants = 0;
            if (enseignant != null)
            {
                var moduleIds = enseignant.EnseignantModules.Select(em => em.ModuleId).Distinct().ToList();
                nbModules = moduleIds.Count;
                if (moduleIds.Count > 0)
                {
                    nbEtudiants = await db.InscriptionModules.AsNoTracking()
                        .Where(i => i.AnneeUniversitaire == annee && moduleIds.Contains(i.ModuleId))
                        .Select(i => i.EtudiantId).Distinct().CountAsync();
                }
            }

            return View(new HomeDashboardViewModel
            {
                Role = "Enseignant",
                DisplayName = nom,
                AnneeScolaire = annee,
                MesModulesAffectes = nbModules,
                MesEtudiantsSuivis = nbEtudiants
            });
        }

        if (User.IsInRole("Etudiant"))
        {
            var fiche = await db.Etudiants.AsNoTracking()
                .Include(e => e.Filiere)
                .FirstOrDefaultAsync(e => e.UserId == compte.Id);

            if (fiche == null)
                return View(new HomeDashboardViewModel { Role = "Etudiant", DisplayName = nom });

            var lignes = await db.InscriptionModules.AsNoTracking()
                .Include(i => i.Module)
                .Where(i => i.EtudiantId == fiche.EtudiantId && i.AnneeUniversitaire == annee)
                .ToListAsync();

            var ids = lignes.Select(l => l.InscriptionId).ToList();
            var absences = ids.Count == 0
                ? new List<SuiviPresence>()
                : await db.PresencesSuivi.AsNoTracking()
                    .Where(p => ids.Contains(p.InscriptionId) && (p.Etat == "A" || p.Etat == "J"))
                    .ToListAsync();

            var moyenne = ResultatsScolaires.CalculerMoyenne(
                lignes.Select(l => (l.Note, (decimal)l.Module.Coefficient)));

            return View(new HomeDashboardViewModel
            {
                Role = "Etudiant",
                DisplayName = nom,
                AnneeScolaire = annee,
                FiliereNom = fiche.Filiere?.Nom,
                MesModulesAnnee = lignes.Count,
                MaMoyenne = moyenne,
                MesAbsencesNonJustifiees = absences.Count(a => a.Etat == "A"),
                MesAbsencesJustifiees = absences.Count(a => a.Etat == "J")
            });
        }

        return View(new HomeDashboardViewModel { DisplayName = nom });
    }

    public IActionResult Privacy() => View();
}