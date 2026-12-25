using System;
using System.Collections.Generic;
using GestionScolarite.Models;
using Microsoft.EntityFrameworkCore;

namespace GestionScolarite.Data;

public partial class ScolariteContext : DbContext
{
    public ScolariteContext(DbContextOptions<ScolariteContext> options)
        : base(options)
    {
    }

    public virtual DbSet<Etudiant> Etudiants { get; set; }

    public virtual DbSet<Filiere> Filieres { get; set; }

    public virtual DbSet<FiliereTraduction> FiliereTraductions { get; set; }

    public virtual DbSet<Module> Modules { get; set; }

    public virtual DbSet<ModuleTraduction> ModuleTraductions { get; set; }

    // AJOUTÉ : gestion des inscriptions.
    public virtual DbSet<InscriptionModule>
        InscriptionModules
    { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Etudiant>(entity =>
        {
            entity.HasKey(e => e.EtudiantId).HasName("PK__Etudiant__E0BCA2548C3E59F5");

            entity.HasOne(d => d.Filiere).WithMany(p => p.Etudiants)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Etudiant_Filiere");
        });

        modelBuilder.Entity<Filiere>(entity =>
        {
            entity.HasKey(e => e.FiliereId).HasName("PK__Filiere__06F9FDB4A9188CBF");
        });

        modelBuilder.Entity<FiliereTraduction>(entity =>
        {
            entity.HasOne(d => d.Filiere).WithMany(p => p.FiliereTraductions).HasConstraintName("FK_FiliereTraduction_Filiere");
        });

        modelBuilder.Entity<Module>(entity =>
        {
            entity.HasKey(e => e.ModuleId).HasName("PK__Module__2B7477A713D41ADB");

            entity.HasOne(d => d.Filiere).WithMany(p => p.Modules)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Module_Filiere");
        });

        modelBuilder.Entity<ModuleTraduction>(entity =>
        {
            entity.HasOne(d => d.Module).WithMany(p => p.ModuleTraductions).HasConstraintName("FK_ModuleTraduction_Module");
        });

        // AJOUTÉ : configuration de la table InscriptionModule.
        modelBuilder.Entity<InscriptionModule>(entity =>
        {
            // Clé primaire.
            entity.HasKey(e => e.InscriptionId);

            // Date automatique d'inscription.
            entity.Property(e => e.DateInscription)
                .HasDefaultValueSql("(getdate())");

            // Statut par défaut.
            entity.Property(e => e.Statut)
                .HasDefaultValue("Inscrit");

            // Relation avec Etudiant.
            entity.HasOne(e => e.Etudiant)
                .WithMany(e => e.InscriptionModules)
                .HasForeignKey(e => e.EtudiantId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Inscription_Etudiant");

            // Relation avec Module.
            entity.HasOne(e => e.Module)
                .WithMany(m => m.InscriptionModules)
                .HasForeignKey(e => e.ModuleId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Inscription_Module");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
