// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

// Write your JavaScript code.
// AJOUTÉ : gérer le changement de langue.
document.addEventListener("DOMContentLoaded", function () {

    const culture = document.getElementById("culture");
    const form = document.getElementById("languageForm");

    // Vérifier que les éléments existent.
    if (culture && form instanceof HTMLFormElement) {

        culture.addEventListener("change", function () {

            // Envoyer automatiquement le formulaire.
            form.requestSubmit();

        });
    }
});