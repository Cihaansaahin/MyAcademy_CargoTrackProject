// Faz 15.4 — Admin Genel Bakış grafikleri. Önceden view'da inline <script> idi; dosyaya taşındı (CSP'yi ileride
// 'unsafe-inline' olmadan sıkılaştırmak için bir adım). Chart.js (4.4.7, SRI'lı) bu dosyadan ÖNCE yüklenir.
//
// Grafiklerin VERİSİ ve RENKLERİ sunucuda üretilir (ViewComponent → canvas'ın data-chart özniteliği, renkler
// CargoStatusPalette'ten). Burada sadece: ortak görünüm ayarları, Türkçe ipucu metni, halkanın ortasında toplam.
(function () {
    'use strict';
    if (!window.Chart) return;   // CDN yüklenemediyse sayfa yine çalışsın (sadece grafik yok)

    var numberTr = new Intl.NumberFormat('tr-TR');
    var percentTr = new Intl.NumberFormat('tr-TR', { style: 'percent', maximumFractionDigits: 1 });

    // Şablonun yazı tipi ve renkleri (panel.css ile aynı)
    Chart.defaults.font.family = "'Hanken Grotesk', system-ui, sans-serif";
    Chart.defaults.font.size = 13;
    Chart.defaults.color = '#43474e';
    Chart.defaults.plugins.tooltip.backgroundColor = '#001e3c';
    Chart.defaults.plugins.tooltip.padding = 10;
    Chart.defaults.plugins.tooltip.cornerRadius = 8;
    Chart.defaults.plugins.tooltip.usePointStyle = true;

    // Halka grafiğin ortasına toplamı yazar: options.plugins.centerTotal = { label: "kargo" } olan grafiklerde
    var centerTotal = {
        id: 'centerTotal',
        afterDraw: function (chart, args, options) {
            if (!options || !options.label || chart.config.type !== 'doughnut') return;
            var meta = chart.getDatasetMeta(0);
            if (!meta.data.length) return;

            var total = chart.data.datasets[0].data.reduce(function (sum, v) { return sum + v; }, 0);
            var x = meta.data[0].x, y = meta.data[0].y, ctx = chart.ctx;

            ctx.save();
            ctx.textAlign = 'center';
            ctx.textBaseline = 'middle';
            ctx.fillStyle = '#0b1c30';
            ctx.font = "700 28px 'Hanken Grotesk', system-ui, sans-serif";
            ctx.fillText(numberTr.format(total), x, y - 8);
            ctx.fillStyle = '#43474e';
            ctx.font = "600 12px 'Hanken Grotesk', system-ui, sans-serif";
            ctx.fillText(options.label, x, y + 16);
            ctx.restore();
        }
    };
    Chart.register(centerTotal);

    document.querySelectorAll('canvas[data-chart]').forEach(function (canvas) {
        var config = JSON.parse(canvas.dataset.chart);
        config.options = config.options || {};
        config.options.plugins = config.options.plugins || {};

        // İpucu: "Teslim edildi: 13 kargo (%40,6)" / "Kabul edilen: 5"
        config.options.plugins.tooltip = {
            callbacks: {
                label: function (item) {
                    var value = item.raw || 0;
                    if (item.chart.config.type !== 'doughnut')
                        return ' ' + item.dataset.label + ': ' + numberTr.format(value);

                    var total = item.dataset.data.reduce(function (sum, v) { return sum + v; }, 0);
                    return ' ' + item.label + ': ' + numberTr.format(value) + ' kargo (' + percentTr.format(total ? value / total : 0) + ')';
                }
            }
        };

        new Chart(canvas, config);
    });
})();
