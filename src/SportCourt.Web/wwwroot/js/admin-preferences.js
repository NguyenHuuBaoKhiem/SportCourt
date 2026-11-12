(() => {
    try {
        if (localStorage.getItem("sportcourt-admin-theme") === "dark") {
            document.documentElement.dataset.bsTheme = "dark";
        }
        if (localStorage.getItem("sportcourt-admin-sidebar") === "collapsed") {
            document.documentElement.setAttribute("data-admin-collapsed", "");
        }
    } catch {
        // The interface still works when browser storage is unavailable.
    }
})();
