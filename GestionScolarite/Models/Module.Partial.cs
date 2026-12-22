using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;

namespace GestionScolarite.Models;

// AJOUTÉ : associer les métadonnées à la classe Module.
[ModelMetadataType(typeof(ModuleMetadata))]
public partial class Module
{
}

// AJOUTÉ : personnaliser les traductions et les validations.
public class ModuleMetadata
{
    [Display(Name = "ModuleTitle")]
    [Required(ErrorMessage = "Required")]
    public string Intitule { get; set; } = null!;

    [Display(Name = "Coefficient")]
    [Required(ErrorMessage = "Required")]
    public decimal Coefficient { get; set; }

    [Display(Name = "Program")]
    public int FiliereId { get; set; }

    [Display(Name = "Program")]
    public Filiere Filiere { get; set; } = null!;
}