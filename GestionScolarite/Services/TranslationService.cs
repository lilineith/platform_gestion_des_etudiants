using GestionScolarite.Data;
using GestionScolarite.Models;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System.Globalization;

namespace GestionScolarite.Services;

public class TranslationService
{
    private readonly ScolariteContext _context;

    // AJOUTÉ : injection du contexte de la base de données.
    public TranslationService(ScolariteContext context)
    {
        _context = context;
    }

    // AJOUTÉ : récupérer la langue sélectionnée.
    // fr-FR, en-US ou ar-MA.
    public string GetCurrentLanguage()
    {
        return CultureInfo.CurrentUICulture.Name;
    }

    // AJOUTÉ : récupérer les traductions des filières.
    public async Task<Dictionary<int, string>> GetFilieresAsync()
    {
        var langue = GetCurrentLanguage();

        return await _context.FiliereTraductions
            .AsNoTracking()
            .Where(t => t.Langue == langue)
            .ToDictionaryAsync(
                t => t.FiliereId,
                t => t.Nom
            );
    }

    // AJOUTÉ : récupérer les traductions des modules.
    public async Task<Dictionary<int, string>> GetModulesAsync()
    {
        var langue = GetCurrentLanguage();

        return await _context.ModuleTraductions
            .AsNoTracking()
            .Where(t => t.Langue == langue)
            .ToDictionaryAsync(
                t => t.ModuleId,
                t => t.Intitule
            );
    }

    // AJOUTÉ : traduire les filières destinées à l'affichage.
    public async Task TraduireFilieresAsync(
        IEnumerable<Filiere> filieres)
    {
        var traductions = await GetFilieresAsync();

        foreach (var filiere in filieres)
        {
            if (traductions.TryGetValue(
                filiere.FiliereId, out var nomTraduit)
                && !string.IsNullOrWhiteSpace(nomTraduit))
            {
                filiere.Nom = nomTraduit;
            }
        }
    }

    // AJOUTÉ : traduire les modules et leurs filières.
    public async Task TraduireModulesAsync(
        IEnumerable<Module> modules)
    {
        var traductions = await GetModulesAsync();

        foreach (var module in modules)
        {
            if (traductions.TryGetValue(
                module.ModuleId, out var intituleTraduit)
                && !string.IsNullOrWhiteSpace(intituleTraduit))
            {
                module.Intitule = intituleTraduit;
            }
        }

        // Traduire également les noms des filières.
        await TraduireFilieresAsync(
            modules.Select(m => m.Filiere)
        );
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

                // Utiliser le nom original si la traduction
                // est absente ou vide.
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