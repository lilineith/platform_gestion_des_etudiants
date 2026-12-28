using System.ComponentModel.DataAnnotations;

namespace GestionScolarite.Models;

public class EnseignantViewModel
{
    public int EnseignantId { get; set; }
    [Required, StringLength(100)] public string Nom { get; set; } = "";
    [Required, StringLength(100)] public string Prenom { get; set; } = "";
    [Required, EmailAddress, StringLength(256)] public string Email { get; set; } = "";
    [Phone, StringLength(30)] public string? Telephone { get; set; }
    [Required, StringLength(100)] public string Specialite { get; set; } = "";
    public bool EstActif { get; set; }
    public string? Version { get; set; }
    public string? UserId { get; set; }
    [DataType(DataType.Password)] public string? Password { get; set; }
    [DataType(DataType.Password)] public string? Confirmation { get; set; }
}
