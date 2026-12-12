(() => {
    const el = id => document.getElementById(id);
    const form = document.querySelector('form');
    const api = '/api/v1/donation-forms/' + encodeURIComponent(location.pathname.split('/').filter(Boolean).pop());
    let info, requestId, busy = false;
    const value = () => /^\d{1,13}([.,]\d{1,2})?$/.test(el('amount').value) ? Number(el('amount').value.replace(',', '.')) : 0;
    const bank = () => info.banks.find(b => b.id === el('bank').value);
    function refresh() {
        requestId = undefined;
        el('payment').hidden = value() <= 0;
        el('minus').disabled = value() <= 0;
        for (const btn of el('presets').children) btn.setAttribute('aria-pressed', Number(btn.value) === value());
        el('iban').textContent = bank().iban.match(/.{1,4}/g).join(' ');
    }
    function currencyChanged() {
        const banks = info.banks.filter(b => b.currency === el('currency').value);
        el('bank').replaceChildren(...banks.map(b => new Option(b.bank + ' · ' + b.iban.slice(-4), b.id)));
        el('presets').replaceChildren();
        if (el('currency').value === 'TRY') for (const n of info.presets) {
            const btn = document.createElement('button');
            btn.type = 'button'; btn.value = n; btn.textContent = n.toLocaleString('tr-TR') + ' ₺';
            btn.onclick = () => { el('amount').value = n; refresh(); };
            el('presets').append(btn);
        }
        refresh();
    }
    async function load() {
        const response = await fetch(api, {credentials:'omit'});
        if (!response.ok) throw Error();
        info = await response.json();
        el('org').textContent = el('holder').textContent = info.name;
        el('currency').replaceChildren(...Array.from(new Set(info.banks.map(b => b.currency)), c => new Option(c,c)));
        el('currency').onchange = currencyChanged;
        el('bank').onchange = el('amount').oninput = refresh;
        for (const [id, step] of [['minus',-1],['plus',1]]) el(id).onclick = () => {
            el('amount').value = Math.max(0, value() + step).toLocaleString('tr-TR',{useGrouping:false}); refresh();
        };
        currencyChanged(); form.hidden = false; el('status').textContent = '';
    }
    form.onsubmit = async event => {
        event.preventDefault();
        if (busy || value() <= 0) return;
        busy = true;
        const selected = bank(), amount = value();
        requestId ??= crypto.randomUUID();
        const controls = [...form.elements]; controls.forEach(control => control.disabled = true);
        try {
            const response = await fetch(api + '/references', {method:'POST', credentials:'omit', headers:{'Content-Type':'application/json'},
                body:JSON.stringify({requestId, accountId:selected.id, amount})});
            if (!response.ok) throw Error();
            const data = await response.json();
            el('ref').textContent = data.reference;
            el('instructions').textContent = [info.name, selected.bank, el('iban').textContent, amount.toLocaleString('tr-TR') + ' ' + selected.currency].join(' · ');
            el('result').hidden = false; form.hidden = true; el('status').textContent = '';
        } catch { el('status').textContent = 'Referans oluşturulamadı. Tekrar deneyin.'; }
        finally { controls.forEach(control => control.disabled = false); busy = false; }
    };
    load().catch(() => el('status').textContent = 'Bağış formuna şu anda ulaşılamıyor.');
})();
