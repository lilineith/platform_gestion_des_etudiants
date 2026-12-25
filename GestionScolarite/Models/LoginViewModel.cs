using System.ComponentModel.DataAnnotations;

namespace GestionScolarite.Models;

public class LoginViewModel
{
    // Adresse électronique.
    [Required]
    [EmailAddress]
    public string Email { get; set; } = string.Empty;

    // Mot de passe.
    [Required]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    // Mémoriser la connexion.
    public bool RememberMe { get; set; }
}