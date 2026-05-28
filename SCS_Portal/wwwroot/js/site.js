window.btnLoad = {
    start(btn) {
        btn.disabled = true;
        btn.classList.add('btn-loading');
    },
    stop(btn) {
        btn.disabled = false;
        btn.classList.remove('btn-loading');
    }
};
