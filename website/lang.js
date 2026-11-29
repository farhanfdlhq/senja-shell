// Halaman utama berbahasa English: arahkan pengunjung berbahasa Indonesia ke /id/ sekali, kecuali sudah memilih bahasa sendiri.
(function () {
  var saved = null;
  try { saved = localStorage.getItem('lang'); } catch (e) {}
  var onRoot = !/\/id\/(index\.html)?$/.test(location.pathname);
  var wantsId = (navigator.languages || [navigator.language]).some(function (l) { return /^id\b|^in\b/i.test(l || ''); });
  if (onRoot && saved === null && wantsId) location.replace('id/');
  document.addEventListener('click', function (e) {
    var a = e.target.closest && e.target.closest('a[data-lang]');
    if (a) try { localStorage.setItem('lang', a.dataset.lang); } catch (err) {}
  });
})();
