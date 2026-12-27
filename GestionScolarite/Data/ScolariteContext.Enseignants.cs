using GestionScolarite.Models;
using Microsoft.EntityFrameworkCore;

namespace GestionScolarite.Data;

public partial class ScolariteContext
{
    // AJOUTÉ : gestion des enseignants.
    public virtual DbSet<Enseignant> Enseignants
    {
        get;
        set;
    }

    // AJOUTÉ : gestion des affectations
    // entre enseignants et modules.
    public virtual DbSet<EnseignantModule> EnseignantModules
    {
        get;
        set;
    }
}