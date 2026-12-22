using System.Globalization;
using GestionScolarite;
using GestionScolarite.Data;
using GestionScolarite.Models;
using GestionScolarite.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Microsoft.Data.SqlClient;

namespace GestionScolarite.Controllers;

public class ModulesController : Controller
{
    private readonly ScolariteContext _context;

    // Service de traduction des données SQL.
    private readonly TranslationService _traductions;

    // Service de traduction des messages RESX.
    private readonly IStringLocalizer<SharedResource> _localizer;

    // Injection des dépendances.
    public ModulesController(
        ScolariteContext context,
        TranslationService traductions,
        IStringLocalizer<SharedResource> localizer)
    {
        _context = context;
        _traductions = traductions;
        _localizer = localizer;
    }

    // Charger les modules avec leurs filières.
    private IQueryable<Module> Lecture()
    {
        return _context.Modules
            .AsNoTracking()
            .Include(m => m.Filiere);
    }

    // GET: Modules
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var liste = await Lecture()
            .OrderBy(m => m.ModuleId)
            .ToListAsync();

        // Traduire les modules et leurs filières.
        await _traductions.TraduireModulesAsync(liste);

        return View(liste);
    }

    // GET: Modules/Details/5
    [HttpGet]
    public Task<IActionResult> Details(int? id)
    {
        return Afficher(id, "Details");
    }

    // GET: Modules/Delete/5
    [HttpGet]
    public Task<IActionResult> Delete(int? id)
    {
        return Afficher(id, "Delete");
    }

    // Méthode commune aux pages Details et Delete.
    private async Task<IActionResult> Afficher(
        int? id, string vue)
    {
        if (id == null)
        {
            return NotFound();
        }

        var module = await Lecture()
            .FirstOrDefaultAsync(m => m.ModuleId == id);

        if (module == null)
        {
            return NotFound();
        }

        // Traduire le module pour l'affichage.
        await _traductions.TraduireModulesAsync(
            new[] { module }
        );

        return View(vue, module);
    }

    // AJOUTÉ : préparer les formulaires Create et Edit.
    private async Task<IActionResult> Formulaire(
        Module module, string vue)
    {
        // Charger la liste déroulante des filières traduites.
        ViewBag.FiliereId =
            await _traductions.GetFilieresSelectListAsync(
                module.FiliereId
            );

        // Charger les traductions déjà enregistrées.
        foreach (var traduction in module.ModuleTraductions)
        {
            var langue = TranslationService.CultureInterface(
                traduction.Langue
            );

            ViewData["trad_" + langue] =
                traduction.Intitule;
        }

        return View(vue, module);
    }

    // AJOUTÉ : GET Modules/Create
    [HttpGet]
    public async Task<IActionResult> Create()
    {
        return await Formulaire(
            new Module(),
            "Create"
        );
    }

    // AJOUTÉ : POST Modules/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        [Bind("Intitule,Coefficient,FiliereId")]
        Module module)
    {
        return await Enregistrer(module, false);
    }

    // AJOUTÉ : GET Modules/Edit/5
    [HttpGet]
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        // Récupérer le module original et ses traductions.
        var module = await _context.Modules
            .AsNoTracking()
            .Include(m => m.ModuleTraductions)
            .FirstOrDefaultAsync(m => m.ModuleId == id);

        if (module == null)
        {
            return NotFound();
        }

        return await Formulaire(module, "Edit");
    }

    // AJOUTÉ : POST Modules/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        int? id,
        [Bind("ModuleId,Intitule,Coefficient,FiliereId")]
        Module module)
    {
        if (id != module.ModuleId)
        {
            return BadRequest();
        }

        return await Enregistrer(module, true);
    }

    // AJOUTÉ : méthode commune de création et modification.
    private async Task<IActionResult> Enregistrer(
        Module saisie, bool modification)
    {
        var vue = modification ? "Edit" : "Create";

        // Le formulaire transmet uniquement FiliereId.
        ModelState.Remove(nameof(Module.Filiere));

        // Vérifier l'existence de la filière.
        if (!await _context.Filieres
            .AnyAsync(f => f.FiliereId == saisie.FiliereId))
        {
            ModelState.AddModelError(
                "FiliereId",
                _localizer["SelectProgram"].Value
            );
        }

        // Récupérer les données du formulaire.
        var formulaire = await Request.ReadFormAsync();

        // CORRIGÉ : gestion du coefficient décimal.
        var brut = formulaire["Coefficient"].ToString();

        ModelState.Remove(nameof(Module.Coefficient));

        // Accepter 2,50 et 2.50.
        var coefficientNormalise = brut.Trim()
            .Replace(',', '.')
            .Replace('٫', '.');

        if (!decimal.TryParse(
                coefficientNormalise,
                NumberStyles.AllowDecimalPoint |
                NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture,
                out var coefficient)
            || coefficient < -999.99m
            || coefficient > 999.99m
            || decimal.Round(coefficient, 2) != coefficient)
        {
            // Conserver la saisie incorrecte.
            ModelState.SetModelValue(
                "Coefficient", brut, brut
            );

            ModelState.AddModelError(
                "Coefficient",
                _localizer["InvalidNumber"].Value
            );
        }
        else
        {
            // Affecter le coefficient valide.
            saisie.Coefficient = coefficient;
        }

        // AJOUTÉ : récupérer les traductions.
        var textes = new Dictionary<string, string>();

        foreach (var langue in new[]
        {
            "fr-FR",
            "en-US",
            "ar-MA"
        })
        {
            var champ = "trad_" + langue;

            if (!formulaire.TryGetValue(
                champ, out var valeur))
            {
                continue;
            }

            var texte = valeur.ToString().Trim();

            // Conserver les traductions en cas d'erreur.
            ViewData[champ] = texte;

            // Respecter la longueur maximale SQL.
            if (texte.Length > 100)
            {
                ModelState.AddModelError(
                    "",
                    _localizer["Error"].Value
                );
            }

            textes[TranslationService.CodeSql(langue)] =
                texte;
        }

        // Vérifier toutes les validations.
        if (!ModelState.IsValid)
        {
            return await Formulaire(saisie, vue);
        }

        Module cible;

        if (modification)
        {
            // Récupérer le module existant.
            var existant = await _context.Modules
                .Include(m => m.ModuleTraductions)
                .FirstOrDefaultAsync(
                    m => m.ModuleId == saisie.ModuleId
                );

            if (existant == null)
            {
                return NotFound();
            }

            cible = existant;
        }
        else
        {
            // Créer un nouveau module.
            cible = new Module();

            _context.Modules.Add(cible);
        }

        // Affecter les informations principales.
        cible.Intitule = saisie.Intitule;
        cible.Coefficient = saisie.Coefficient;
        cible.FiliereId = saisie.FiliereId;

        // AJOUTÉ : gérer les traductions SQL.
        foreach (var (langue, texte) in textes)
        {
            var ligne = cible.ModuleTraductions
                .FirstOrDefault(t =>
                    string.Equals(
                        t.Langue,
                        langue,
                        StringComparison.OrdinalIgnoreCase
                    ));

            // Supprimer une traduction vidée.
            if (texte.Length == 0)
            {
                if (ligne != null)
                {
                    _context.ModuleTraductions.Remove(ligne);
                }
            }

            // Ajouter une nouvelle traduction.
            else if (ligne == null)
            {
                cible.ModuleTraductions.Add(
                    new ModuleTraduction
                    {
                        Langue = langue,
                        Intitule = texte
                    }
                );
            }

            // Modifier une traduction existante.
            else
            {
                ligne.Intitule = texte;
            }
        }

        try
        {
            // Enregistrer le module et ses traductions.
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return NotFound();
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is SqlException
            { Number: 2601 or 2627 or 547 })
        {
            ModelState.AddModelError(
                "",
                _localizer["Error"].Value
            );

            return await Formulaire(saisie, vue);
        }

        return RedirectToAction(nameof(Index));
    }

    // AJOUTÉ : POST Modules/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        // Charger le module et ses traductions.
        var module = await _context.Modules
            .Include(m => m.ModuleTraductions)
            .FirstOrDefaultAsync(m => m.ModuleId == id);

        if (module == null)
        {
            return NotFound();
        }

        // Supprimer les traductions associées.
        _context.ModuleTraductions.RemoveRange(
            module.ModuleTraductions
        );

        // Supprimer le module.
        _context.Modules.Remove(module);

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return NotFound();
        }

        return RedirectToAction(nameof(Index));
    }
}