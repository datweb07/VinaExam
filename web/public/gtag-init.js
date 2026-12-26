// Never report local development or automated test traffic to the production GA4 property.
(function () {
  var host = window.location.hostname;
  var isLocal = host === 'localhost' || host === '127.0.0.1' || host === '[::1]' || host.endsWith('.localhost');

  window.dataLayer = window.dataLayer || [];
  window.gtag = function gtag() {
    if (!isLocal) {
      window.dataLayer.push(arguments);
    }
  };

  if (isLocal) {
    return;
  }

  var script = document.createElement('script');
  script.async = true;
  script.src = 'https://www.googletagmanager.com/gtag/js?id=G-LVRX0W2136';
  document.head.appendChild(script);

  window.gtag('js', new Date());
  window.gtag('config', 'G-LVRX0W2136');
})();
