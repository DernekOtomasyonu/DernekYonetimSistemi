const tg=window.Telegram?.WebApp;tg?.ready();tg?.expand();
document.getElementById('today').textContent = new Intl.DateTimeFormat('tr-TR', {
    day: 'numeric', month: 'long'
}).format(new Date());
if (tg?.initData) {
    const firstName = tg.initDataUnsafe?.user?.first_name;
    if (firstName) document.getElementById('profile-name').textContent = firstName;
    const applyTheme = () => { document.documentElement.style.colorScheme = tg.colorScheme; };
    applyTheme();
    tg.onEvent('themeChanged', applyTheme);
}
const navigation = document.querySelector('.navigation');
const sections = [...document.querySelectorAll('main > section')];
function showSection(id) {
    sections.forEach(section => section.hidden = section.id !== id);
    navigation.querySelectorAll('button').forEach((button, index) => {
        if (button.dataset.section === id) navigation.style.setProperty('--selected-tab', index);
        if (button.dataset.section === id) button.setAttribute('aria-current','page');
        else button.removeAttribute('aria-current');
    });
    window.scrollTo(0, 0);
    document.querySelector('#' + id + ' h1').focus({ preventScroll: true });
}
document.addEventListener('click', event => {
    const button = event.target.closest('[data-open]');
    if (!button) return;
    showSection(button.dataset.open);
    if (button.dataset.focus) document.getElementById(button.dataset.focus).focus();
});
navigation.addEventListener('click', event => {
    const button = event.target.closest('button');
    if (button && !button.hasAttribute('aria-current')) showSection(button.dataset.section);
});
const file=document.getElementById('file'), preview=document.getElementById('preview'),status=document.getElementById('status'),submit=document.getElementById('submit'),progress=document.getElementById('progress');
document.querySelector('#field-claim').addEventListener('submit',async event=>{
    event.preventDefault();
    const input=document.querySelector('#claim-code'), result=document.querySelector('#claim-result');
    if(!tg?.initData){result.textContent='Telegram oturumu gerekli.';return;}
    try {
        const response=await fetch(location.pathname.replace(/\/$/,'')+'/field/claim',{method:'POST',headers:{'Content-Type':'application/json','X-Telegram-Init-Data':tg.initData},body:JSON.stringify({code:input.value.trim()})});
        result.textContent=response.ok?'Saha kimliğiniz doğrulandı.':'Davet doğrulanamadı.';
        if(response.ok)input.value='';
    } catch {result.textContent='Bağlantı kurulamadı.';}
});
let previewUrl;
if (!tg?.initData) {
    document.getElementById('profile-mode').textContent = 'Önizleme';
    document.getElementById('preview-notice').hidden = false;
    for (const id of ['submit','load-tasks','resolve-label','claim-submit']) document.getElementById(id).disabled = true;
}
function updateFileLabel() {
    document.getElementById('file-label').textContent = file.files[0]?.name || 'Video seç';
}
file.addEventListener('change',()=>{updateFileLabel();if(previewUrl)URL.revokeObjectURL(previewUrl);const f=file.files[0];preview.hidden=!f;if(f){previewUrl=URL.createObjectURL(f);preview.src=previewUrl;}});
document.getElementById('upload').addEventListener('submit',e=>{
e.preventDefault();const f=file.files[0];if(!tg?.initData||!f)return;
if(f.size>50*1024*1024){status.textContent='Video 50 MB sınırını aşıyor.';return;}
submit.disabled=true;progress.hidden=false;progress.value=0;status.textContent='Video yükleniyor…';
const xhr=new XMLHttpRequest();xhr.open('POST',location.pathname.replace(/\/$/,'')+'/upload');xhr.setRequestHeader('Content-Type','application/octet-stream');xhr.setRequestHeader('X-Telegram-Init-Data',tg.initData);xhr.setRequestHeader('X-Video-Name',encodeURIComponent(f.name));xhr.setRequestHeader('X-Video-Description',encodeURIComponent(document.getElementById('description').value));
xhr.upload.onprogress=e=>{if(e.lengthComputable)progress.value=e.loaded/e.total*100;};
xhr.onload=()=>{let r={};try{r=JSON.parse(xhr.responseText);}catch{}if(xhr.status===200){status.textContent='Video CRM sistemine kaydedildi.';progress.value=100;file.value='';updateFileLabel();preview.hidden=true;preview.removeAttribute('src');if(previewUrl)URL.revokeObjectURL(previewUrl);previewUrl=null;tg.HapticFeedback?.notificationOccurred('success');}else status.textContent=r.error||'Yükleme başarısız. Telegram uygulamasını yeniden açıp deneyin.';submit.disabled=false;};
xhr.onerror=()=>{status.textContent='Bağlantı hatası. Tekrar deneyiniz.';submit.disabled=false;};xhr.send(f);
});
