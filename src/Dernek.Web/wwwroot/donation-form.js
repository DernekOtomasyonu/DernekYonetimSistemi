(() => {
    const el = id => document.getElementById(id);
    const form = el('donation-form');
    const api = form.dataset.api;
    const amountField = el('amount');
    const currencyButton = el('currency');
    const bankButton = el('bank');
    const selection = el('account-selection');
    const pickerSearch = el('picker-search');
    const pickerOptions = el('picker-options');
    const ibanQrPanel = el('iban-qr-panel');
    const ibanQrTrigger = el('show-iban-qr');
    const amountMeasure = el('amount-measure');
    const ibanQrImage = el('iban-qr-image');
    const ibanQrStatus = el('iban-qr-status');
    const currencyNames = { TRY: 'Türk lirası', USD: 'ABD doları', EUR: 'Euro', GBP: 'İngiliz sterlini' };
    const currencyMarks = { TRY: '₺', USD: '$', EUR: '€', GBP: '£' };
    const moneyFormatters = new Map();
    const ibanQrImages = new Map();
    const draftAmountPattern = /^(?:[0-9]{1,13}(?:\.[0-9]{0,2})?)?$/;
    const amountInputFormatter = new Intl.NumberFormat('en-US', { useGrouping: false, maximumFractionDigits: 2 });
    let info, requestId, activePicker, selectedCurrency, selectedBank;
    let busy = false, referenceCreated = false, qrVersion = 0;
    let lastAcceptedAmount = '';

    function money(amount, currency) {
        if (!moneyFormatters.has(currency)) {
            moneyFormatters.set(currency, new Intl.NumberFormat('tr-TR', { style: 'currency', currency }));
        }
        return moneyFormatters.get(currency).format(amount);
    }

    function amount() {
        const raw = amountField.value;
        return /^[0-9]{1,13}(?:\.[0-9]{1,2})?$/.test(raw) ? Number(raw) : 0;
    }

    function status(text) {
        el('status').textContent = text;
        el('status-panel').hidden = !text;
    }

    function fitAmount() {
        amountMeasure.textContent = amountField.value || '0';
        const measuredWidth = amountMeasure.getBoundingClientRect().width;
        const availableWidth = amountField.clientWidth - 2;
        if (measuredWidth > 0 && availableWidth > 0) {
            const size = Math.max(24, Math.min(36, Math.floor(36 * availableWidth / measuredWidth)));
            amountField.style.fontSize = size + 'px';
        }
    }

    function refresh() {
        fitAmount();
        const value = amount();
        const invalid = amountField.value !== '' && value <= 0 && document.activeElement !== amountField;
        amountField.setAttribute('aria-invalid', invalid ? 'true' : 'false');
        el('amount-error').hidden = !invalid;
        for (const button of el('presets').children) {
            button.setAttribute('aria-pressed', Number(button.value) === value ? 'true' : 'false');
        }
        el('minus').disabled = busy || referenceCreated || value <= 0;
        el('plus').disabled = busy || referenceCreated;
        el('quick-trigger').disabled = busy || referenceCreated;
        el('submit').disabled = busy || referenceCreated || value <= 0 || !selectedBank;
        el('submit-label').textContent = busy ? 'Referans Oluşturuluyor…'
            : value > 0 ? 'Havale Referansı Oluştur' : 'Bağış tutarını girin';
    }

    function changeInput() {
        lastAcceptedAmount = amountField.value;
        requestId = undefined;
        el('submit-error').textContent = '';
        el('iban-copy-status').textContent = '';
        refresh();
    }

    function allowsAmountInsertion(text) {
        const { value, selectionStart, selectionEnd } = amountField;
        return draftAmountPattern.test(value.slice(0, selectionStart) + text.replaceAll(',', '.') + value.slice(selectionEnd));
    }

    function acceptAmountInput() {
        const { value, selectionStart, selectionEnd } = amountField;
        const normalized = value.replaceAll(',', '.');
        if (!draftAmountPattern.test(normalized)) {
            const position = Math.min(selectionStart, lastAcceptedAmount.length);
            amountField.value = lastAcceptedAmount;
            amountField.setSelectionRange(position, position);
            return;
        }
        if (value !== normalized) {
            amountField.value = normalized;
            amountField.setSelectionRange(selectionStart, selectionEnd);
        }
        if (amountField.value !== lastAcceptedAmount) changeInput();
    }

    function availableBanks() {
        return info.banks.filter(item => item.currency === selectedCurrency);
    }

    function formatIban(iban) {
        return iban.match(/.{1,4}/g).join(' ');
    }

    function changeBank(bank) {
        hideIbanQr();
        selectedBank = bank;
        el('bank-text').textContent = bank.bank;
        const iban = formatIban(bank.iban);
        bankButton.setAttribute('aria-label', 'Alıcı banka: ' + bank.bank + ', IBAN: ' + iban);
        el('iban').textContent = iban;
        changeInput();
    }

    function changeCurrency(currency) {
        selectedCurrency = currency;
        el('currency-text').textContent = currency;
        el('currency-mark').textContent = currencyMarks[currency] ?? currency[0];
        currencyButton.setAttribute('aria-label', 'Para birimi: ' + currency);
        changeBank(availableBanks()[0]);
        el('presets').replaceChildren();
        if (currency === 'TRY') {
            for (const preset of info.presets) {
                const button = document.createElement('button');
                button.type = 'button';
                button.value = preset;
                button.textContent = money(preset, 'TRY');
                button.addEventListener('click', () => {
                    amountField.value = amountInputFormatter.format(preset);
                    changeInput();
                    el('quick-amounts').hidePopover();
                    amountField.focus({ preventScroll: true });
                });
                el('presets').append(button);
            }
        }
        refresh();
    }

    function availableCurrencies() {
        return [...new Set(info.banks.map(item => item.currency))];
    }

    function closePicker() {
        if (!activePicker) return;
        activePicker.setAttribute('aria-expanded', 'false');
        selection.hidden = true;
        form.hidden = false;
        el('workspace-heading').hidden = false;
        activePicker.focus();
        activePicker = undefined;
    }

    function filterPicker() {
        const query = pickerSearch.value.trim().toLocaleLowerCase('tr-TR');
        const compactQuery = query.replace(/\s/g, '');
        let hasResults = false;
        for (const row of pickerOptions.children) {
            row.hidden = !row.dataset.search.includes(query) && !row.dataset.compact.includes(compactQuery);
            hasResults ||= !row.hidden;
        }
        el('picker-empty').hidden = hasResults;
    }

    function openPicker(trigger, title, placeholder, options) {
        if (busy || referenceCreated || !info) return;

        activePicker = trigger;
        trigger.setAttribute('aria-expanded', 'true');
        el('picker-title').textContent = title;
        pickerSearch.value = '';
        pickerSearch.placeholder = placeholder;
        pickerSearch.setAttribute('aria-label', placeholder);
        pickerOptions.replaceChildren();
        for (const option of options) {
            const row = document.createElement('li');
            row.dataset.search = (option.title + ' ' + option.detail).toLocaleLowerCase('tr-TR');
            row.dataset.compact = option.detail.replace(/\s/g, '').toLocaleLowerCase('tr-TR');
            const button = document.createElement('button');
            button.type = 'button';
            button.className = 'picker-control picker-option';
            button.setAttribute('aria-pressed', String(option.selected));

            const mark = document.createElement('span');
            mark.className = option.icon ? 'picker-mark icon' : 'picker-mark';
            mark.setAttribute('aria-hidden', 'true');
            mark.textContent = option.mark;

            const label = document.createElement('span');
            label.className = 'picker-option-label';
            const name = document.createElement('strong');
            name.textContent = option.title;
            const detail = document.createElement('small');
            detail.textContent = option.detail;
            label.append(name, detail);

            const check = document.createElement('span');
            check.className = 'picker-end icon';
            check.setAttribute('aria-hidden', 'true');
            check.textContent = option.selected ? 'check' : '';

            button.append(mark, label, check);
            button.addEventListener('click', () => {
                if (!option.selected) option.select();
                closePicker();
            });
            row.append(button);
            pickerOptions.append(row);
        }

        filterPicker();
        form.hidden = true;
        el('workspace-heading').hidden = true;
        selection.hidden = false;
        pickerSearch.focus();
    }

    function setControls() {
        for (const control of [amountField, bankButton, currencyButton, ...el('presets').children]) {
            control.disabled = busy || referenceCreated;
        }
        form.setAttribute('aria-busy', busy ? 'true' : 'false');
        refresh();
    }

    async function copy(value, field, live, success) {
        if (!value) return false;
        let message = success;
        let copied = true;
        try {
            await navigator.clipboard.writeText(value);
        } catch {
            copied = false;
            const range = document.createRange();
            range.selectNodeContents(field);
            const selection = window.getSelection();
            selection.removeAllRanges();
            selection.addRange(range);
            message = 'Metin seçildi. Cihazınızın kopyalama komutunu kullanın.';
        }
        live.textContent = message;
        return copied;
    }

    async function load() {
        el('retry').hidden = true;
        status('Bağış formu yükleniyor…');
        try {
            const response = await fetch(api, { credentials: 'omit' });
            if (!response.ok) throw new Error();
            info = await response.json();
            if (!info.banks.length) throw new Error();
            el('org').textContent = el('holder').textContent = info.name;
            const currencies = availableCurrencies();
            changeCurrency(currencies.includes('TRY') ? 'TRY' : currencies[0]);
            form.hidden = false;
            fitAmount();
            el('quick-trigger').hidden = false;
            status('');
        } catch {
            status('Bağış formuna şu anda ulaşılamıyor.');
            el('retry').hidden = false;
        }
    }

    currencyButton.addEventListener('click', () => openPicker(currencyButton, 'Para Birimi Seç', 'Para birimi ara', availableCurrencies().map(currency => ({
        title: currencyNames[currency] ?? currency,
        detail: currency,
        mark: currencyMarks[currency] ?? currency[0],
        selected: currency === selectedCurrency,
        select: () => changeCurrency(currency)
    }))));
    bankButton.addEventListener('click', () => openPicker(bankButton, 'Alıcı Bankayı Seç', 'Banka adı veya IBAN ara', availableBanks().map(bank => ({
        title: bank.bank,
        detail: bank.currency + ' · ' + formatIban(bank.iban),
        mark: 'account_balance',
        icon: true,
        selected: bank.id === selectedBank?.id,
        select: () => changeBank(bank)
    }))));
    el('picker-close').addEventListener('click', closePicker);
    pickerSearch.addEventListener('input', filterPicker);
    selection.addEventListener('keydown', event => {
        if (event.key === 'Escape') {
            event.preventDefault();
            closePicker();
            return;
        }
        if (event.key !== 'ArrowUp' && event.key !== 'ArrowDown') return;
        const options = [...pickerOptions.querySelectorAll('li:not([hidden]) button')];
        if (!options.length) return;
        const index = options.indexOf(document.activeElement);
        event.preventDefault();
        const step = event.key === 'ArrowDown' ? 1 : -1;
        options[index < 0 ? (step > 0 ? 0 : options.length - 1) : (index + step + options.length) % options.length].focus();
    });
    if (typeof ResizeObserver !== 'undefined') {
        const observer = new ResizeObserver(fitAmount);
        observer.observe(amountMeasure);
        observer.observe(amountField.parentElement);
    }
    amountField.closest('.amount-panel').addEventListener('pointerdown', event => {
        if (event.button !== 0 || amountField.disabled || event.target.closest('button, input, label')) return;
        event.preventDefault();
        amountField.focus({ preventScroll: true });
    });
    amountField.addEventListener('keydown', event => {
        if (event.ctrlKey || event.metaKey || event.key.length !== 1) return;
        if (!allowsAmountInsertion(event.key)) event.preventDefault();
    });
    amountField.addEventListener('beforeinput', event => {
        if (event.data == null || !event.inputType?.startsWith('insert')) return;
        if (!allowsAmountInsertion(event.data)) event.preventDefault();
    });
    amountField.addEventListener('paste', event => {
        if (event.clipboardData && !allowsAmountInsertion(event.clipboardData.getData('text'))) event.preventDefault();
    });
    amountField.addEventListener('drop', event => {
        if (event.dataTransfer && !draftAmountPattern.test(event.dataTransfer.getData('text').replaceAll(',', '.'))) event.preventDefault();
    });
    amountField.addEventListener('input', acceptAmountInput);
    amountField.addEventListener('compositionend', acceptAmountInput);
    amountField.addEventListener('focus', refresh);
    amountField.addEventListener('blur', () => {
        if (amountField.value.endsWith('.')) {
            amountField.value = amountField.value.slice(0, -1);
            changeInput();
        } else {
            refresh();
        }
    });
    for (const [id, delta] of [['minus', -1], ['plus', 1]]) {
        el(id).addEventListener('click', () => {
            const next = Math.max(0, amount() + delta);
            if (next < 1e13) amountField.value = next ? amountInputFormatter.format(next) : '';
            changeInput();
        });
    }
    el('copy-iban').addEventListener('click', () => copy(selectedBank?.iban, el('iban'), el('iban-copy-status'), 'IBAN kopyalandı.'));
    function loadIbanQr(accountId) {
        if (!ibanQrImages.has(accountId)) {
            const url = api + '/accounts/' + encodeURIComponent(accountId) + '/iban-qr?format=svg';
            const request = fetch(url, { credentials: 'omit' }).then(async response => {
                if (!response.ok) throw new Error();
                return URL.createObjectURL(await response.blob());
            }).catch(error => {
                ibanQrImages.delete(accountId);
                throw error;
            });
            ibanQrImages.set(accountId, request);
        }
        return ibanQrImages.get(accountId);
    }

    function hideIbanQr() {
        qrVersion++;
        ibanQrPanel.hidden = true;
        ibanQrTrigger.setAttribute('aria-expanded', 'false');
        ibanQrTrigger.setAttribute('aria-label', 'Karekod Göster');
        el('iban-qr-label').textContent = 'Karekod';
    }

    ibanQrTrigger.addEventListener('click', async () => {
        if (!selectedBank) return;
        if (!ibanQrPanel.hidden) {
            hideIbanQr();
            return;
        }
        const accountId = selectedBank.id;
        const version = ++qrVersion;
        ibanQrImage.hidden = true;
        ibanQrStatus.textContent = 'Karekod yükleniyor…';
        ibanQrPanel.hidden = false;
        ibanQrTrigger.setAttribute('aria-expanded', 'true');
        ibanQrTrigger.setAttribute('aria-label', 'Karekodu Gizle');
        el('iban-qr-label').textContent = 'Gizle';
        ibanQrPanel.scrollIntoView({ block: 'nearest' });
        try {
            const src = await loadIbanQr(accountId);
            if (version !== qrVersion) return;
            ibanQrImage.src = src;
            try {
                await ibanQrImage.decode();
            } catch (error) {
                if (version === qrVersion) {
                    ibanQrImages.delete(accountId);
                    URL.revokeObjectURL(src);
                }
                throw error;
            }
            if (version !== qrVersion) return;
            ibanQrImage.hidden = false;
            ibanQrStatus.textContent = '';
        } catch {
            if (version === qrVersion) {
                ibanQrStatus.textContent = 'Karekod yüklenemedi. IBAN’ı kopyalayabilirsiniz.';
            }
        }
    });
    el('copy-reference').addEventListener('click', () => copy(el('ref').textContent, el('ref'), el('reference-copy-status'), 'Havale referansı kopyalandı.'));
    el('retry').addEventListener('click', load);
    el('new-reference').addEventListener('click', () => {
        referenceCreated = false;
        amountField.value = '';
        el('result').hidden = true;
        el('form-footer').hidden = false;
        el('reference-copy-status').textContent = '';
        changeInput();
        setControls();
        amountField.focus();
    });

    form.addEventListener('submit', async event => {
        event.preventDefault();
        const selected = selectedBank;
        const value = amount();
        if (busy || referenceCreated || !selected || value <= 0) return;
        busy = true;
        el('submit-error').textContent = '';
        setControls();
        try {
            requestId ??= crypto.randomUUID();
            const response = await fetch(api + '/references', {
                method: 'POST',
                credentials: 'omit',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ requestId, accountId: selected.id, amount: value })
            });
            if (!response.ok) throw new Error();
            const data = await response.json();
            el('ref').textContent = data.reference;
            el('confirmed-amount').textContent = money(value, selected.currency);
            referenceCreated = true;
            el('form-footer').hidden = true;
            el('result').hidden = false;
            el('reference-title').focus();
        } catch {
            el('submit-error').textContent = 'Referans oluşturulamadı. Lütfen tekrar deneyin.';
        } finally {
            busy = false;
            setControls();
        }
    });

    load();
})();
