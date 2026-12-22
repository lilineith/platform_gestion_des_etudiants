using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;

namespace GestionScolarite.Models;

// Associer les métadonnées à la classe Etudiant.
[ModelMetadataType(typeof(EtudiantMetadata))]
public partial class Etudiant
{
}

// MODIFIÉ : utiliser les clés de traduction des fichiers .resx.
public class EtudiantMetadata
{
    // MODIFIÉ : traduction du nom.
    [Display(Name = "LastName")]
    [Required(ErrorMessage = "Required")]
    public string Nom { get; set; } = null!;

    // MODIFIÉ : traduction du prénom.
    [Display(Name = "FirstName")]
    [Required(ErrorMessage = "Required")]
    public string Prenom { get; set; } = null!;

    // MODIFIÉ : traduction du label et du message de validation.
    [Display(Name = "Email")]
    [Required(ErrorMessage = "Required")]
    [EmailAddress(ErrorMessage = "InvalidEmail")]
    public string Email { get; set; } = null!;

    // MODIFIÉ : traduction de la date de naissance.
    [Display(Name = "BirthDate")]
    public DateOnly? DateNaissance { get; set; }

    // MODIFIÉ : traduction du téléphone.
    [Display(Name = "Phone")]
    public string? Telephone { get; set; }

    // MODIFIÉ : traduction de la clé étrangère.
    [Display(Name = "Program")]
    public int FiliereId { get; set; }

    // AJOUTÉ : traduction de la propriété de navigation.
    [Display(Name = "Program")]
    public Filiere Filiere { get; set; } = null!;
}