using GestionScolarite.Data;
using GestionScolarite.Models;
using GestionScolarite.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GestionScolarite.Controllers;

public class HomeController(
    ScolariteContext db,
    UserManager<ApplicationUser> users) : Controller
{
    public async Task<IActionResult> Index()
    {
        if (User.Identity?.IsAuthenticated != true)
            return View(new HomeDashboardViewModel());

        var compte = await users.GetUserAsync(User);
        if (compte == null || !compte.EstActif)
            return View(new HomeDashboardViewModel());

        var annee = InscriptionService.Annee;
        var nom = $"{compte.Prenom} {compte.Nom}".Trim();

        if (User.IsInRole("Admin"))
        {
            var inscriptionsAnnee = await db.InscriptionModules.AsNoTracking()
                .Where(i => i.AnneeUniversitaire == annee)
                .Select(i => i.InscriptionId)
                .ToListAsync();

            var absA = inscriptionsAnnee.Count == 0
                ? 0
                : await db.PresencesSuivi.AsNoTracking()
                    .CountAsync(p => p.Etat == "A" && inscriptionsAnnee.Contains(p.InscriptionId));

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
                ModulesNotesAnnee = await db.InscriptionModules.AsNoTracking()
                    .CountAsync(i => i.AnneeUniversitaire == annee && i.Note != null),
                AbsencesNonJustifieesAnnee = absA
            });
        }

        if (User.IsInRole("Enseignant"))
        {
            var enseignant = await db.Enseignants.AsNoTracking()
                .Include(e => e.EnseignantModules)
                .FirstOrDefaultAsync(e => e.UserId == compte.Id);

            int nbModules = 0;
            int nbEtudiants = 0;

            if (enseignant != null)
            {
                var moduleIds = enseignant.EnseignantModules
                    .Where(em => EF.Property<string>(em, "AnneeUniversitaire") == annee)
                    .Select(em => em.ModuleId)
                    .Distinct()
                    .ToList();

                // Fallback si la propriété d'année n'est pas mappée ainsi
                if (moduleIds.Count == 0 && enseignant.EnseignantModules.Count > 0)
                {
                    moduleIds = enseignant.EnseignantModules
                        .Select(em => em.ModuleId)
                        .Distinct()
                        .ToList();
                }

                nbModules = moduleIds.Count;

                if (moduleIds.Count > 0)
                {
                    nbEtudiants = await db.InscriptionModules.AsNoTracking()
                        .Where(i => i.AnneeUniversitaire == annee && moduleIds.Contains(i.ModuleId))
                        .Select(i => i.EtudiantId)
                        .Distinct()
                        .CountAsync();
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
                ? []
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