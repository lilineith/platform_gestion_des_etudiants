using Microsoft.AspNetCore.Identity;
using System.ComponentModel.DataAnnotations;

namespace GestionScolarite.Models;

// AJOUTÉ : personnalisation de l'utilisateur Identity.
public class ApplicationUser : IdentityUser
{
    // Nom de l'utilisateur.
    [Required]
    [StringLength(100)]
    public string Nom { get; set; } = string.Empty;

    // Prénom de l'utilisateur.
    [Required]
    [StringLength(100)]
    public string Prenom { get; set; } = string.Empty;

    // Permet à l'administrateur de désactiver un compte.
    public bool EstActif { get; set; } = true;

    // Date de création du compte.
    public DateTime DateCreation { get; set; } = DateTime.UtcNow;
}