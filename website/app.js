// Ganti tema pada gambar utama.
document.querySelectorAll('.themes button').forEach(function (btn) {
  btn.addEventListener('click', function () {
    var t = btn.dataset.theme;
    document.querySelectorAll('.themes button').forEach(function (b) { b.setAttribute('aria-pressed', b === btn); });
    document.querySelectorAll('.screen img').forEach(function (img) { img.classList.toggle('on', img.dataset.theme === t); });
  });
});

// Salin perintah verifikasi.
document.querySelectorAll('.copy').forEach(function (btn) {
  var label = btn.textContent;
  btn.addEventListener('click', function () {
    var text = document.getElementById(btn.dataset.copy).textContent;
    navigator.clipboard.writeText(text).then(function () {
      btn.textContent = btn.dataset.done;
      setTimeout(function () { btn.textContent = label; }, 1500);
    });
  });
});
