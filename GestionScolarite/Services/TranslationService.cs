using GestionScolarite.Data;
using GestionScolarite.Models;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System.Globalization;

namespace GestionScolarite.Services;

public class TranslationService
{
    private readonly ScolariteContext _context;

    public TranslationService(ScolariteContext context)
    {
        _context = context;
    }

    private static string GetCurrentLanguage()
    {
        var culture = CultureInfo.CurrentUICulture.Name;
        return string.IsNullOrWhiteSpace(culture) ? "fr-FR" : culture;
    }

    public async Task TraduireModulesAsync(IEnumerable<Module> modules)
    {
        if (modules == null) return;

        var liste = modules.ToList();
        if (liste.Count == 0) return;

        var langue = GetCurrentLanguage();
        var ids = liste.Select(m => m.ModuleId).Distinct().ToList();

        var traductions = await _context.ModuleTraductions
            .AsNoTracking()
            .Where(t => ids.Contains(t.ModuleId) && t.Langue == langue)
            .ToDictionaryAsync(t => t.ModuleId, t => t.Intitule);

        foreach (var m in liste)
        {
            if (traductions.TryGetValue(m.ModuleId, out var intitule) && !string.IsNullOrWhiteSpace(intitule))
                m.Intitule = intitule;
        }

        var filieres = liste
            .Where(m => m.Filiere != null)
            .Select(m => m.Filiere)
            .DistinctBy(f => f.FiliereId)
            .ToList();

        if (filieres.Count > 0)
        {
            await TraduireFilieresAsync(filieres);
        }
    }

    public async Task TraduireFilieresAsync(IEnumerable<Filiere> filieres)
    {
        if (filieres == null) return;

        var liste = filieres.Where(f => f != null).ToList();
        if (liste.Count == 0) return;

        var langue = GetCurrentLanguage();
        var ids = liste.Select(f => f.FiliereId).Distinct().ToList();

        var traductions = await _context.FiliereTraductions
            .AsNoTracking()
            .Where(t => ids.Contains(t.FiliereId) && t.Langue == langue)
            .ToDictionaryAsync(t => t.FiliereId, t => t.Nom);

        foreach (var f in liste)
        {
            if (traductions.TryGetValue(f.FiliereId, out var nom) && !string.IsNullOrWhiteSpace(nom))
                f.Nom = nom;
        }
    }

    // AJOUTÉ : traduire les listes déroulantes.
    // Utilisé dans les formulaires Create et Edit.
    public async Task<SelectList> GetFilieresSelectListAsync(
        int? selectedId = null)
    {
        var langue = GetCurrentLanguage();

        var filieres = await _context.Filieres
            .AsNoTracking()
            .Select(f => new
            {
                f.FiliereId,
                Nom = f.FiliereTraductions
                    .Where(t => t.Langue == langue
                        && t.Nom.Trim() != "")
                    .Select(t => t.Nom)
                    .FirstOrDefault() ?? f.Nom
            })
            .OrderBy(f => f.Nom)
            .ToListAsync();

        return new SelectList(
            filieres,
            "FiliereId",
            "Nom",
            selectedId
        );
    }

    // Compatibilité avec les formulaires de traduction.
    public static string CodeSql(string culture)
    {
        return culture;
    }

    public static string CultureInterface(string code)
    {
        return code;
    }
}