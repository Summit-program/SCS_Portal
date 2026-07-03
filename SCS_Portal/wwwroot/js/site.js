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
