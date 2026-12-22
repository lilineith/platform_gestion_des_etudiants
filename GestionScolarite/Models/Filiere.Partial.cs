using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;

namespace GestionScolarite.Models;

// AJOUTÉ : associer les métadonnées à la classe Filiere.
[ModelMetadataType(typeof(FiliereMetadata))]
public partial class Filiere
{
}

// AJOUTÉ : personnaliser les traductions et les validations.
public class FiliereMetadata
{
    [Display(Name = "Name")]
    [Required(ErrorMessage = "Required")]
    public string Nom { get; set; } = null!;

    [Display(Name = "Code")]
    [Required(ErrorMessage = "Required")]
    public string Code { get; set; } = null!;

    [Display(Name = "Students")]
    public ICollection<Etudiant> Etudiants { get; set; }
        = new List<Etudiant>();

    [Display(Name = "Modules")]
    public ICollection<Module> Modules { get; set; }
        = new List<Module>();
}