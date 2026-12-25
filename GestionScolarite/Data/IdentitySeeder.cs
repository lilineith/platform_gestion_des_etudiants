using GestionScolarite.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace GestionScolarite.Data;

public static class IdentitySeeder
{
    public static async Task InitializeAsync(
        IServiceProvider serviceProvider)
    {
        // Gestion des rôles.
        var roleManager = serviceProvider
            .GetRequiredService<RoleManager<IdentityRole>>();

        // AJOUTÉ : gestion des utilisateurs.
        var userManager = serviceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();

        // AJOUTÉ : récupération de la configuration.
        var configuration = serviceProvider
            .GetRequiredService<IConfiguration>();

        // Création des rôles.
        string[] roles =
        {
            "Admin",
            "Enseignant",
            "Etudiant"
        };

        foreach (var role in roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                var result = await roleManager.CreateAsync(
                    new IdentityRole(role));

                VerifierResultat(result);
            }
        }

        // AJOUTÉ : vérifier si un administrateur existe déjà.
        var admins = await userManager
            .GetUsersInRoleAsync("Admin");

        if (admins.Count > 0)
        {
            return;
        }

        // Récupérer les identifiants depuis la configuration.
        var email = configuration["InitialAdmin:Email"];
        var password = configuration["InitialAdmin:Password"];

        // Ne rien créer si les identifiants sont absents.
        if (string.IsNullOrWhiteSpace(email) ||
            string.IsNullOrWhiteSpace(password))
        {
            return;
        }

        // Ne jamais attribuer automatiquement le rôle Admin
        // à un compte existant.
        if (await userManager.FindByEmailAsync(email) != null)
        {
            throw new InvalidOperationException(
                "Cette adresse email est déjà utilisée.");
        }

        // AJOUTÉ : création du premier administrateur.
        var admin = new ApplicationUser
        {
            Nom = "Administrateur",
            Prenom = "Principal",
            UserName = email,
            Email = email,
            EstActif = true,
            DateCreation = DateTime.UtcNow
        };

        var db = serviceProvider
            .GetRequiredService<ApplicationDbContext>();

        // Enregistrer le compte et son rôle ensemble.
        await using var transaction =
            await db.Database.BeginTransactionAsync();

        // Identity assure le hachage du mot de passe.
        var creation = await userManager.CreateAsync(
            admin, password);

        VerifierResultat(creation);

        // Affectation du rôle Admin.
        var affectation = await userManager
            .AddToRoleAsync(admin, "Admin");

        VerifierResultat(affectation);

        await transaction.CommitAsync();
    }

    // Vérifier les erreurs retournées par Identity.
    private static void VerifierResultat(
        IdentityResult resultat)
    {
        if (!resultat.Succeeded)
        {
            var erreurs = string.Join(", ",
                resultat.Errors.Select(e => e.Description));

            throw new InvalidOperationException(erreurs);
        }
    }
}