using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Microsoft.Data.SqlClient;
using GestionScolarite.Models;
using GestionScolarite.Data;
using GestionScolarite.Services;
using GestionScolarite;
using Microsoft.AspNetCore.Authorization;
namespace GestionScolarite.Controllers;

[Authorize(Roles = "Admin")]
public class FilieresController : Controller
{
    private readonly ScolariteContext _context;

    // Traduction des textes de l'interface avec les fichiers RESX.
    private readonly IStringLocalizer<SharedResource> _localizer;

    // AJOUTÉ : traduction des données provenant de SQL Server.
    private readonly TranslationService _traductions;

    // MODIFIÉ : injection des trois dépendances.
    public FilieresController(
        ScolariteContext context,
        IStringLocalizer<SharedResource> localizer,
        TranslationService traductions)
    {
        _context = context;
        _localizer = localizer;
        _traductions = traductions;
    }

    // GET: Filieres
    public async Task<IActionResult> Index()
    {
        // MODIFIÉ : charger les filières et leurs étudiants.
        // AsNoTracking évite d'enregistrer les noms traduits
        // dans la table Filiere.
        var filieres = await _context.Filieres
            .AsNoTracking()
            .Include(f => f.Etudiants)
            .OrderBy(f => f.FiliereId)
            .ToListAsync();

        // AJOUTÉ : traduire les noms des filières.
        await _traductions.TraduireFilieresAsync(filieres);

        return View(filieres);
    }

    // GET: Filieres/Details/5
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var filiere = await _context.Filieres
            .AsNoTracking()
            .Include(f => f.Etudiants)
            .FirstOrDefaultAsync(f => f.FiliereId == id);

        if (filiere == null)
        {
            return NotFound();
        }

        // AJOUTÉ : traduire le nom de la filière.
        await _traductions.TraduireFilieresAsync(
            new[] { filiere }
        );

        return View(filiere);
    }

    // GET: Filieres/Create
    public IActionResult Create()
    {
        return View(new Filiere());
    }

    // POST: Filieres/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        [Bind("Nom,Code")] Filiere filiere)
    {
        // AJOUTÉ : récupérer les traductions du formulaire.
        var traductions = await LireTraductionsAsync();

        if (ModelState.IsValid)
        {
            // AJOUTÉ : associer les traductions à la filière.
            foreach (var traduction in traductions)
            {
                if (!string.IsNullOrWhiteSpace(traduction.Value))
                {
                    filiere.FiliereTraductions.Add(
                        new FiliereTraduction
                        {
                            Langue = traduction.Key,
                            Nom = traduction.Value
                        }
                    );
                }
            }

            try
            {
                // Enregistrer la filière et ses traductions.
                _context.Filieres.Add(filiere);

                await _context.SaveChangesAsync();

                return RedirectToAction(nameof(Index));
            }
            catch (DbUpdateException ex)
                when (ex.InnerException is SqlException
                { Number: 2601 or 2627 })
            {
                ModelState.AddModelError(
                    "",
                    _localizer["Error"].Value
                );
            }
        }

        return View(filiere);
    }

    // GET: Filieres/Edit/5
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        // MODIFIÉ : récupérer le nom original ainsi que
        // toutes les traductions enregistrées.
        var filiere = await _context.Filieres
            .AsNoTracking()
            .Include(f => f.FiliereTraductions)
            .FirstOrDefaultAsync(f => f.FiliereId == id);

        if (filiere == null)
        {
            return NotFound();
        }

        // AJOUTÉ : remplir les champs de traduction du formulaire.
        foreach (var traduction in filiere.FiliereTraductions)
        {
            var langue = TranslationService.CultureInterface(
                traduction.Langue
            );

            ViewData["trad_" + langue] = traduction.Nom;
        }

        return View(filiere);
    }

    // POST: Filieres/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        int? id,
        [Bind("FiliereId,Nom,Code")] Filiere filiere)
    {
        if (id != filiere.FiliereId)
        {
            return NotFound();
        }

        // AJOUTÉ : récupérer les traductions saisies.
        var traductions = await LireTraductionsAsync();

        if (!ModelState.IsValid)
        {
            return View(filiere);
        }

        // AJOUTÉ : récupérer la filière avec ses traductions.
        var filiereExistante = await _context.Filieres
            .Include(f => f.FiliereTraductions)
            .FirstOrDefaultAsync(f => f.FiliereId == id);

        if (filiereExistante == null)
        {
            return NotFound();
        }

        // Modifier les informations principales.
        filiereExistante.Nom = filiere.Nom;
        filiereExistante.Code = filiere.Code;

        // AJOUTÉ : mettre à jour les traductions.
        foreach (var traduction in traductions)
        {
            var ligne = filiereExistante.FiliereTraductions
                .FirstOrDefault(t =>
                    t.Langue == traduction.Key);

            // Supprimer une traduction si son champ est vidé.
            if (string.IsNullOrWhiteSpace(traduction.Value))
            {
                if (ligne != null)
                {
                    _context.FiliereTraductions.Remove(ligne);
                }
            }

            // Ajouter une traduction inexistante.
            else if (ligne == null)
            {
                filiereExistante.FiliereTraductions.Add(
                    new FiliereTraduction
                    {
                        Langue = traduction.Key,
                        Nom = traduction.Value
                    }
                );
            }

            // Modifier une traduction existante.
            else
            {
                ligne.Nom = traduction.Value;
            }
        }

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            if (!FiliereExists(filiere.FiliereId))
            {
                return NotFound();
            }

            throw;
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is SqlException
            { Number: 2601 or 2627 })
        {
            ModelState.AddModelError(
                "",
                _localizer["Error"].Value
            );

            return View(filiere);
        }

        return RedirectToAction(nameof(Index));
    }

    // GET: Filieres/Delete/5
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        // Charger les étudiants et les modules associés.
        var filiere = await _context.Filieres
            .AsNoTracking()
            .Include(f => f.Etudiants)
            .Include(f => f.Modules)
            .AsSplitQuery()
            .FirstOrDefaultAsync(f => f.FiliereId == id);

        if (filiere == null)
        {
            return NotFound();
        }

        // AJOUTÉ : traduire le nom affiché.
        await _traductions.TraduireFilieresAsync(
            new[] { filiere }
        );

        return View(filiere);
    }

    // POST: Filieres/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        // MODIFIÉ : charger également les traductions.
        var filiere = await _context.Filieres
            .Include(f => f.FiliereTraductions)
            .FirstOrDefaultAsync(f => f.FiliereId == id);

        if (filiere == null)
        {
            return NotFound();
        }

        // Vérifier la présence des étudiants.
        bool contientEtudiants = await _context.Etudiants
            .AnyAsync(e => e.FiliereId == id);

        if (contientEtudiants)
        {
            TempData["Erreur"] =
                _localizer["ProgramHasStudents"].Value;

            return RedirectToAction(nameof(Index));
        }

        // Vérifier la présence des modules.
        bool contientModules = await _context.Modules
            .AnyAsync(m => m.FiliereId == id);

        if (contientModules)
        {
            TempData["Erreur"] =
                _localizer["ProgramHasModules"].Value;

            return RedirectToAction(nameof(Index));
        }

        // AJOUTÉ : supprimer les traductions associées.
        _context.FiliereTraductions.RemoveRange(
            filiere.FiliereTraductions
        );

        // Supprimer la filière.
        _context.Filieres.Remove(filiere);

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is SqlException
            { Number: 547 })
        {
            TempData["Erreur"] =
                _localizer["Error"].Value;

            return RedirectToAction(nameof(Index));
        }

        TempData["Succes"] =
            _localizer["ProgramDeleted"].Value;

        return RedirectToAction(nameof(Index));
    }

    // AJOUTÉ : méthode commune pour récupérer les traductions
    // des formulaires Create et Edit.
    private async Task<Dictionary<string, string>>
        LireTraductionsAsync()
    {
        var formulaire = await Request.ReadFormAsync();

        var traductions = new Dictionary<string, string>();

        // Les trois langues disponibles dans l'application.
        var langues = new[]
        {
            "fr-FR",
            "en-US",
            "ar-MA"
        };

        foreach (var langue in langues)
        {
            var champ = "trad_" + langue;

            // Un champ absent conserve la traduction existante.
            if (!formulaire.TryGetValue(champ, out var valeur))
            {
                continue;
            }

            var texte = valeur.ToString().Trim();

            // Conserver la saisie en cas d'erreur.
            ViewData[champ] = texte;

            // Respecter la taille de la colonne SQL.
            if (texte.Length > 100)
            {
                ModelState.AddModelError(
                    "",
                    _localizer["Error"].Value
                );
            }

            traductions[TranslationService.CodeSql(langue)] =
                texte;
        }

        return traductions;
    }

    // Vérifier l'existence de la filière.
    private bool FiliereExists(int? id)
    {
        return _context.Filieres
            .Any(f => f.FiliereId == id);
    }
}