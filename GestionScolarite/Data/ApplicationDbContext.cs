using GestionScolarite.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace GestionScolarite.Data;

// AJOUTÉ : contexte réservé à l'authentification
// et à la gestion des utilisateurs et des rôles.
public class ApplicationDbContext
    : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(
        DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        // Conserver la configuration par défaut d'Identity.
        base.OnModelCreating(builder);
    }
}