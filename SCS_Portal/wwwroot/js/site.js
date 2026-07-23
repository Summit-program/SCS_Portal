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

// Safety net: a very common pattern is btnLoad.start(saveBtn) → on success hide the modal and
// reload, re-enabling only on the error path. Because modal footer buttons are static elements
// reused across opens, a successful save leaves them stuck disabled until a full page refresh.
// Whenever a Bootstrap modal finishes hiding, reset any button still in the loading state inside
// it — so the next open always starts fresh. (Bootstrap 5 modal events bubble to document.)
document.addEventListener('hidden.bs.modal', function (e) {
    e.target.querySelectorAll('.btn-loading').forEach(function (b) { window.btnLoad.stop(b); });
});

// Global session-expiry guard: any AJAX reply that signals an expired session sends the user
// straight to Login instead of leaving them stuck on a "Session expired" toast with no way out.
// jQuery is loaded before this file, so $ is available. Covers every $.ajax call app-wide.
if (window.jQuery) {
    jQuery(document).ajaxComplete(function (_e, xhr) {
        var r = xhr && xhr.responseJSON;
        if (r && (r.sessionExpired === true ||
                 (r.success === false && /session expired/i.test(r.message || '')))) {
            window.location.href = '/Home/Login';
        }
    });
}
