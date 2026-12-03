// "Son sorgulanan gönderiler" — SADECE bu tarayıcıda (localStorage), sunucuya hiçbir şey gitmez.
// Sadece takip numarası saklanır; durum bilgisi saklanmaz (bayatlar, ayrıca paylaşılan bilgisayarda görünür).
const RecentTracking = (() => {
    const key = 'cargotrack.recentTracking';
    const max = 5;
    const pattern = /^MYC-\d{4}-[1-9]\d{5}$/;   // TrackingNumber.IsValid ile aynı biçim

    const read = () => {
        try {
            const list = JSON.parse(localStorage.getItem(key) || '[]');
            // localStorage'ı kullanıcı (ya da bir eklenti) değiştirebilir → okurken de doğrula
            return Array.isArray(list) ? list.filter(x => typeof x === 'string' && pattern.test(x)) : [];
        } catch {
            return [];
        }
    };

    return {
        // Detay sayfası: bulunan numarayı listenin başına ekler
        add(number) {
            if (!pattern.test(number)) return;
            const list = [number, ...read().filter(x => x !== number)].slice(0, max);
            localStorage.setItem(key, JSON.stringify(list));
        },

        // Takip sayfası: listeyi çizer
        render() {
            const section = document.getElementById('recent-section');
            const container = document.getElementById('recent-list');
            if (!section || !container) return;

            const list = read();
            section.hidden = list.length === 0;
            container.replaceChildren();

            for (const number of list) {
                const link = document.createElement('a');
                link.href = '/takip/' + encodeURIComponent(number);
                link.className = 'bg-white rounded-lg border border-outline-variant border-l-4 border-l-surface-tint p-4 flex justify-between items-center hover:shadow-sm transition-shadow';

                const text = document.createElement('span');
                text.className = 'font-body-md font-bold text-on-background';
                text.textContent = number;   // innerHTML DEĞİL: metin olarak basılır (XSS yok)

                const icon = document.createElement('span');
                icon.className = 'material-symbols-outlined text-outline';
                icon.textContent = 'arrow_forward';

                link.append(text, icon);
                container.append(link);
            }

            document.getElementById('recent-clear')?.addEventListener('click', () => {
                localStorage.removeItem(key);
                section.hidden = true;
            }, { once: true });
        }
    };
})();
