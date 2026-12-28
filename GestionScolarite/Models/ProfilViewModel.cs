using System;
using System.ComponentModel.DataAnnotations;

namespace GestionScolarite.Models;

public class ProfilViewModel
{
    [Required(ErrorMessage = "Required")]
    [StringLength(50)]
    [Display(Name = "LastName")]
    public string Nom { get; set; } = string.Empty;

    [Required(ErrorMessage = "Required")]
    [StringLength(50)]
    [Display(Name = "FirstName")]
    public string Prenom { get; set; } = string.Empty;

    [Required(ErrorMessage = "Required")]
    [StringLength(100)]
    [EmailAddress(ErrorMessage = "InvalidEmail")]
    [Display(Name = "Email")]
    public string Email { get; set; } = string.Empty;

    [StringLength(20)]
    [Display(Name = "Phone")]
    public string? Telephone { get; set; }

    // Champs affichés en lecture seule
    public string Role { get; set; } = string.Empty;
    public bool EstActif { get; set; }
    public DateTime DateCreation { get; set; }
    public string? FiliereNom { get; set; }
    public string? Specialite { get; set; }
    public bool EstEtudiant { get; set; }
    public bool EstEnseignant { get; set; }
}