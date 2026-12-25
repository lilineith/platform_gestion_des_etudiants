(() => {
    const filtres = document.querySelector('#filtres');
    const saisie = document.querySelector('#saisie');
    let modifie = false;
    saisie?.addEventListener('input', () => { modifie = true; });
    saisie?.addEventListener('submit', () => { modifie = false; });
    window.addEventListener('beforeunload', e => {
        if (modifie) { e.preventDefault(); e.returnValue = true; }
    });
    if (filtres instanceof HTMLFormElement) {
        for (const id of ['annee','filiere','module']) {
            document.getElementById(id)?.addEventListener('change', () => {
                const url = new URL(filtres.action, location.href);
                const data = new FormData(filtres);
                url.searchParams.set('annee', String(data.get('annee')));
                url.searchParams.set('filiereId', String(data.get('filiereId') || 0));
                url.searchParams.set('moduleId', id === 'filiere' ? '0' : String(data.get('moduleId') || 0));
                location.assign(url.href);
            });
        }
    }
    document.getElementById('presents')?.addEventListener('click', () => {
        for (const choix of document.querySelectorAll('#saisie select')) {
            if (choix instanceof HTMLSelectElement && !choix.value) {
                choix.value = 'P';
                modifie = true;
            }
        }
    });
})();
