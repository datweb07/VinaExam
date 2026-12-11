(function () {
  try {
    var pref = localStorage.getItem('vinaexam_theme');
    var isDark =
      pref === 'dark' ||
      (pref !== 'light' && window.matchMedia('(prefers-color-scheme: dark)').matches);
    if (isDark) document.documentElement.classList.add('dark');
  } catch (e) {
    // Ignore storage access errors in restricted contexts.
  }
})();
