(() => {
    const app = window.Telegram?.WebApp;
    const appPath = location.pathname.replace(/\/$/, '');
    const base = appPath + '/field';
    const get = id => document.getElementById(id);
    const states = ['Taslak', 'Atandı', 'Kabul edildi', 'Başlangıç kaydedildi', 'İnceleme bekliyor', 'Onaylandı', 'Düzeltme istendi', 'İptal'];
    const actions = { 1: [2, 'Görevi kabul et'], 2: [3, 'Başlangıcı kaydet'], 3: [4, 'İncelemeye sun'], 6: [4, 'Yeniden incelemeye sun'] };
    let key, tasks = [], syncing = false, resync = false, retryTimer, retryDelay = 5000;
    const mediaTypes = ['image/jpeg', 'image/png', 'video/mp4', 'video/webm'];
    const message = text => { get('task-status').textContent = text; };
    const button = (label, callback) => {
        const element = document.createElement('button');
        element.type = 'button'; element.textContent = label; element.addEventListener('click', callback);
        return element;
    };
    async function send(path, options) {
        const controller = new AbortController();
        const timer = setTimeout(() => controller.abort(), 60000);
        try {
            const response = await fetch(base + path, { ...options, signal: controller.signal, cache: 'no-store' });
            if (!response.ok) throw Object.assign(new Error('İstek onaylanmadı.'), { status: response.status });
            return response.status === 204 ? null : await response.json();
        } finally { clearTimeout(timer); }
    }
    async function request(path, body) {
        return send(path, {
            method: body === undefined ? 'GET' : 'POST', cache: 'no-store',
            headers: { 'X-Telegram-Init-Data': app.initData, 'Content-Type': 'application/json' },
            body: body === undefined ? undefined : JSON.stringify(body)
        });
    }
    // Hissedar sicili yalnız oturum belleğinde kalır. Sunucunun inceleme kararı çevrimdışıyken de geçerlidir.
    const requiresReview = task => task.requiresReview === true || task.shares?.some(s => s.eligible === false) === true;
    const cacheTasks = () => sessionStorage.setItem(key + '.tasks', JSON.stringify(tasks.map(task => {
        const { shares, ...summary } = task;
        return { ...summary, shareCount: shares?.length ?? 0, requiresReview: requiresReview(task) };
    })));
    const commandKey = row => key + '.command.' + row.command.commandId;
    const storeCommand = row => localStorage.setItem(commandKey(row), JSON.stringify(row));
    const removeCommand = row => localStorage.removeItem(commandKey(row));
    const pending = () => Object.keys(localStorage).filter(k => k.startsWith(key + '.command.'))
        .map(k => localStorage.getItem(k)).filter(Boolean).map(v => JSON.parse(v));
    async function withMediaStore(mode, action) {
        const db = await new Promise((resolve, reject) => {
            const open = indexedDB.open('dernek-field-media', 1);
            open.onupgradeneeded = () => open.result.createObjectStore('files', { keyPath: 'id' }).createIndex('owner', 'owner');
            open.onsuccess = () => resolve(open.result);
            open.onerror = () => reject(open.error);
        });
        try {
            return await new Promise((resolve, reject) => {
                const tx = db.transaction('files', mode);
                const result = action(tx.objectStore('files'));
                tx.oncomplete = () => resolve(result?.result);
                tx.onabort = () => reject(tx.error);
                tx.onerror = () => reject(tx.error);
            });
        } finally { db.close(); }
    }
    async function uploadMedia(taskId, file, commandId) {
        if (file.size === 0 || file.size > 50 * 1024 * 1024) throw new Error('En fazla 50 MB medya seçin.');
        const digest = new Uint8Array(await crypto.subtle.digest('SHA-256', await file.arrayBuffer()));
        const sha256 = Array.from(digest, b => b.toString(16).padStart(2, '0')).join('');
        const upload = await request('/media', { commandId, taskId, mime: file.type, size: file.size, sha256 });
        const path = '/media/' + upload.id, status = await request(path);
        if (status.state !== 0) {
            if (![1, 2, 3, 4, 8].includes(status.state))
                throw Object.assign(new Error('Dosya yönetici incelemesi gerektiriyor.'), { status: 409 });
            return;
        }
        const received = new Set(status.parts), size = 1024 * 1024;
        for (let offset = 0, n = 0; offset < file.size; offset += size, n++) {
            if (received.has(n)) continue;
            await send(path + '/parts/' + n, { method: 'PUT',
                headers: { 'X-Telegram-Init-Data': app.initData, 'Content-Type': 'application/octet-stream' },
                body: file.slice(offset, Math.min(offset + size, file.size)) });
            message('Medya yükleniyor: ' + Math.min(100, Math.floor((offset + size) * 100 / file.size)) + '%');
        }
        await request(path + '/complete', {});
    }
    async function showPendingMedia(issues) {
        if (!key) return;
        const mediaIds = await withMediaStore('readonly', store => store.index('owner').getAllKeys(key));
        for (const id of mediaIds) {
            const line = document.createElement('p');
            line.textContent = 'Cihazda bekleyen medya ';
            line.append(button('Gönderim kuyruğundan kaldır', async () => {
                await withMediaStore('readwrite', store => store.delete(id)); draw();
            }));
            issues.append(line);
        }
    }
    function draw() {
        const root = get('field-tasks'), issues = get('field-issues');
        const fileInputs = new Map(Array.from(root.querySelectorAll('input[type=file]'),
            input => [input.dataset.taskId, input]));
        const expanded = new Map(Array.from(root.querySelectorAll('details[data-group]'),
            group => [group.dataset.group, group.open]));
        root.replaceChildren(); issues.replaceChildren();
        const mediaIssues = document.createElement('div');
        issues.append(mediaIssues);
        showPendingMedia(mediaIssues).catch(() => { mediaIssues.textContent = 'Cihazın medya depolamasına erişilemiyor.'; });
        const queue = pending();
        const pendingByTask = new Map(queue.map(item => [item.taskId, item]));
        const taskIds = new Set(tasks.map(task => task.id));
        const addPendingStatus = (target, item) => {
            const line = document.createElement('p');
            line.className = 'task-notice';
            line.setAttribute('role', 'status');
            line.textContent = item.issue || 'Görev kaydı sunucu teyidi bekliyor.';
            if (item.issue) line.append(button('Bekleyen isteği kaldır', () => { removeCommand(item); draw(); }));
            target.append(line);
        };
        for (const item of queue) if (!taskIds.has(item.taskId)) addPendingStatus(issues, item);
        const groups = new Map();
        for (const task of tasks) {
            const section = document.createElement('section'), heading = document.createElement('h3'), summary = document.createElement('p');
            heading.textContent = task.title;
            const count = task.shares?.length ?? task.shareCount ?? 0;
            summary.textContent = [task.title.includes(task.animalTag) ? null : task.animalTag,
                count ? count + ' hisse' : null, states[task.state], new Date(task.dueUtc).toLocaleDateString('tr-TR')]
                .filter(Boolean).join(' · ');
            section.append(heading, summary);
            const pendingItem = pendingByTask.get(task.id);
            if (pendingItem) addPendingStatus(section, pendingItem);
            if (task.shares?.length) {
                const roster = document.createElement('ol');
                roster.className = 'task-roster';
                roster.setAttribute('aria-label', 'Atanmış hisseler');
                for (const share of task.shares) {
                    const row = document.createElement('li');
                    const number = document.createElement('span');
                    number.textContent = String(share.position);
                    number.setAttribute('aria-label', 'Hisse ' + share.position);
                    const donor = document.createElement('span');
                    donor.textContent = share.donor;
                    const code = document.createElement('code');
                    code.textContent = share.shareCode ? share.shareCode.slice(-8).toUpperCase() : '';
                    code.title = 'Hisse kodu';
                    row.append(number, donor, code);
                    if (share.eligible === false) {
                        const alert = document.createElement('small');
                        alert.textContent = 'Merkez incelemesi gerekiyor';
                        row.append(alert);
                    }
                    roster.append(row);
                }
                section.append(roster);
            } else if (count > 0) {
                const offline = document.createElement('p');
                offline.textContent = 'Hissedarlar bağlantı kurulunca gösterilecek.';
                section.append(offline);
            }
            const blocked = requiresReview(task);
            if (blocked) {
                const notice = document.createElement('p');
                notice.setAttribute('role', 'status');
                notice.className = 'task-notice';
                notice.textContent = 'Görev merkez incelemesi bekliyor. Güncel durumu almak için görevleri yenileyin.';
                section.append(notice);
            }
            const action = blocked ? null : actions[task.state];
            if (action && !pendingItem) {
                const consent = document.createElement('input'); consent.type = 'checkbox';
                if (task.allowsLocation && navigator.geolocation) {
                    const label = document.createElement('label');
                    label.append(consent, ' Bu kayda konumumu ekle'); section.append(label);
                }
                section.append(button(action[1], async event => {
                    const control = event.currentTarget; control.disabled = true;
                    try {
                        const command = { commandId: crypto.randomUUID(), revision: task.revision, clientUtc: new Date().toISOString(), state: action[0] };
                        if (consent.checked) {
                            const position = await new Promise((ok, fail) => navigator.geolocation.getCurrentPosition(ok, fail, { timeout: 10000 }));
                            command.latitudeE5 = Math.round(position.coords.latitude * 100000);
                            command.longitudeE5 = Math.round(position.coords.longitude * 100000);
                        }
                        const current = pending();
                        if (!current.some(x => x.taskId === task.id)) { storeCommand({ taskId: task.id, command }); }
                        draw(); await sync();
                    } catch { message('Kayıt hazırlanamadı. Depolama ve konum iznini kontrol edin.'); control.disabled = false; }
                }));
            }
            if (!blocked) {
                const media = fileInputs.get(task.id) || document.createElement('input');
                media.dataset.taskId = task.id;
                media.type = 'file'; media.multiple = true; media.accept = mediaTypes.join(',');
                media.setAttribute('aria-label', task.title + ' · Fotoğraf veya video seç');
                const upload = document.createElement('details');
                upload.className = 'task-upload';
                upload.open = Boolean(media.files?.length);
                const label = document.createElement('summary');
                label.textContent = 'Fotoğraf veya video ekle';
                upload.append(label, media, button('Görev medyasını yükle', async event => {
                    const control = event.currentTarget, files = Array.from(media.files);
                    if (!files.length) { message('Önce bir dosya seçin.'); return; }
                    control.disabled = true;
                    try {
                        if (files.some(file => !file.size || file.size > 50 * 1024 * 1024)) throw new Error('Her dosya en fazla 50 MB olabilir.');
                        if (files.some(file => !mediaTypes.includes(file.type))) throw new Error('JPEG, PNG, MP4 veya WebM dosyası seçin.');
                        await withMediaStore('readwrite', store => { for (const file of files) store.add({ owner: key, id: crypto.randomUUID(), taskId: task.id, file }); });
                        media.value = ''; message(files.length + ' dosya bu cihazda gönderim bekliyor.'); await sync();
                    }
                    catch (e) { message(e.message || 'Yükleme tamamlanamadı.'); }
                    finally { control.disabled = false; }
                }));
                section.append(upload);
            }
            if (!task.group) { root.append(section); continue; }
            let group = groups.get(task.group.id);
            if (!group) {
                group = document.createElement('details');
                group.className = 'task-group';
                group.dataset.group = task.group.id;
                group.open = expanded.get(task.group.id) ?? groups.size === 0;
                const title = document.createElement('summary');
                title.textContent = task.group.name;
                group.append(title);
                groups.set(task.group.id, group);
                root.append(group);
            }
            group.append(section);
        }
    }
    async function refreshAssignments() {
        try { tasks = await request('/tasks'); }
        catch (e) {
            if (e.status !== 403) throw e;
            // Yalnız doğrulanmış görev listesi erişim reddi tüm kullanıcı kapsamını sonlandırır.
            tasks = [];
            sessionStorage.removeItem(key + '.tasks');
            get('scan-result').replaceChildren();
            for (const name of Object.keys(localStorage))
                if (name.startsWith(key + '.command.')) localStorage.removeItem(name);
            localStorage.removeItem(key + '.queue');
            try {
                await withMediaStore('readwrite', store => {
                    const cursor = store.index('owner').openKeyCursor(IDBKeyRange.only(key));
                    cursor.onsuccess = () => {
                        const current = cursor.result;
                        if (current) { store.delete(current.primaryKey); current.continue(); }
                    };
                });
                message('Saha erişiminiz kapalı. Bu hesaba ait yerel görev kayıtları temizlendi.');
            } catch { message('Saha erişiminiz kapalı. Cihazdaki bekleyen medyayı temizlemek için depolama erişimi gerekli.'); }
            return false;
        }
        cacheTasks();
        return true;
    }
    function retry() {
        if (!navigator.onLine || retryTimer) return;
        retryTimer = setTimeout(sync, retryDelay);
        retryDelay = Math.min(retryDelay * 2, 60000);
    }
    async function sync() {
        if (!key) return;
        if (syncing) { resync = true; return; }
        clearTimeout(retryTimer); retryTimer = null;
        syncing = true;
        try {
            if (!await refreshAssignments()) return;
            for (const item of pending().filter(x => !x.issue)) {
                try { await request('/tasks/' + item.taskId + '/commands', item.command); }
                catch (e) {
                    if (![403, 404, 409].includes(e.status)) throw e;
                    const queue = pending(), row = queue.find(x => x.command.commandId === item.command.commandId);
                    if (row) row.issue = 'Kayıt onaylanmadı. Atama veya görev durumu değişti.';
                    if (row) storeCommand(row); continue;
                }
                removeCommand(item);
            }
            const ids = await withMediaStore('readonly', store => store.index('owner').getAllKeys(key));
            let incomplete = false, removed = false;
            const byTask = new Map(tasks.map(task => [task.id, task]));
            for (const id of ids) {
                const media = await withMediaStore('readonly', store => store.get(id));
                if (!media || media.owner !== key) continue;
                const ownerTask = byTask.get(media.taskId);
                if (!ownerTask) {
                    await withMediaStore('readwrite', store => store.delete(media.id));
                    removed = true;
                    continue;
                }
                if (requiresReview(ownerTask)) { incomplete = true; continue; }
                try { await uploadMedia(media.taskId, media.file, media.id); }
                catch (e) {
                    if (!e.status || e.status === 401 || e.status === 429 || e.status >= 500) throw e;
                    incomplete = true; continue;
                }
                await withMediaStore('readwrite', store => store.delete(media.id));
            }
            if (!await refreshAssignments()) return;
            retryDelay = 5000;
            message(removed ? 'Ataması kalkan görevlerin bekleyen dosyaları bu cihazdan kaldırıldı.' :
                incomplete ? 'Medya gönderilemedi. Görev durumunu ve dosyaları kontrol edin. Bekleyen kayıtlar cihazda korundu.' :
                pending().length ? 'Bazı görev kayıtları sunucu tarafından onaylanmadı. Bekleyen istekleri inceleyin.' :
                tasks.length ? 'Görevler sunucudan güncellendi.' : 'Atanmış görev yok.');
        } catch (e) {
            if (e.status === 401 || e.status === 403) {
                tasks = []; sessionStorage.removeItem(key + '.tasks');
                get('scan-result').replaceChildren();
                message('Oturumu doğrulamak için Mini App’i Telegram menüsünden yeniden açın. Bekleyen kayıtlar korunuyor.');
            } else {
                message('Sunucuya ulaşılamadı. Bekleyen kayıtlar korunuyor.');
                if (e instanceof TypeError || e.name === 'AbortError' || e.status === 429 || e.status >= 500) retry();
            }
        } finally {
            syncing = false; draw();
            if (resync) { resync = false; void sync(); }
        }
    }
    async function scan(value) {
        try {
            const target = await request('/scan', { value: value.trim() });
            const result = get('scan-result');
            result.replaceChildren(document.createTextNode(target.name));
            const groupId = target.groupId || target.waterProjectId;
            if (groupId) result.append(button(target.waterProjectId ? 'Kuyunun görevlerini aç' : 'Grubun görevlerini aç', async () => {
                await sync();
                const groupTask = tasks.find(t => t.group?.id === groupId);
                if (!groupTask) { result.textContent = 'Bu grupta görüntülenebilir görev bulunamadı.'; return; }
                document.querySelector('.navigation [data-section="tasks"]').click();
                const group = get('field-tasks').querySelector('[data-group="' + CSS.escape(groupId) + '"]');
                if (group) { group.open = true; group.scrollIntoView({ block: 'start' }); }
            }));
        } catch { get('scan-result').textContent = 'Etiket doğrulanamadı veya bu göreve erişiminiz yok.'; }
    }
    async function init() {
        if (!app?.initData || !app.initDataUnsafe?.user?.id) { message('Telegram oturumu gerekli.'); return; }
        const raw = new TextEncoder().encode(location.pathname + '/' + app.initDataUnsafe.user.id);
        key = 'field.' + Array.from(new Uint8Array(await crypto.subtle.digest('SHA-256', raw)), x => x.toString(16).padStart(2, '0')).join('');
        const previous = localStorage.getItem(key + '.queue');
        if (previous) {
            for (const row of JSON.parse(previous)) storeCommand(row);
            localStorage.removeItem(key + '.queue');
        }
        tasks = JSON.parse(sessionStorage.getItem(key + '.tasks') || '[]')
            .filter(task => typeof task.requiresReview === 'boolean');
        draw();
        get('load-tasks').addEventListener('click', sync);
        get('resolve-label').addEventListener('click', () => scan(get('field-scan').value));
        if (app.isVersionAtLeast?.('6.4')) {
            get('camera-label').hidden = false;
            get('camera-label').addEventListener('click', () => app.showScanQrPopup({ text: 'Görev etiketini okutun' }, value => { scan(value); return true; }));
        }
        window.addEventListener('online', sync); await sync();
    }
    if ('serviceWorker' in navigator) navigator.serviceWorker.register('/telegram/worker.js').catch(() => {});
    init().catch(() => message('Saha ekranı yüklenemedi.'));
})();
