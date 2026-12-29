using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Dernek.Common.Enums;
using Dernek.Data.Persistence;
using Dernek.Data.Tenancy;
using Dernek.Domain.Entities;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Business.Services;

public sealed partial class TelegramService(DernekDbContext db, ITenantContext tenant, ICurrentUserContext user, IDataProtectionProvider protection)
{
    public const int MaxVideoBytes = 50 * 1024 * 1024;
    private readonly IDataProtector _protector = protection.CreateProtector("Dernek.Telegram.BotToken.v1");
    private static readonly HttpClient TelegramHttp = new(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(15) };
    public sealed record SettingsView(bool HasToken, string Username, string MiniAppUrl, string MenuText, bool Enabled, DateTime? VerifiedAtUtc, DateTime? MenuConfiguredAtUtc);
    public sealed record VideoInfo(Guid Id, Guid CrmContactId, string SenderName,string? SenderUsername,string FileName,long Size,string Description,TelegramVideoStatus Status,DateTime CreatedAtUtc);
    public sealed record TelegramIdentity(long Id,string Name,string? Username,string Locale="tr");
    private async Task<Guid> AdminAsync(CancellationToken ct)
    {
        var id=tenant.TenantId??throw new InvalidOperationException("Dernek seçilmelidir.");
        var actor=user.UserId??throw new UnauthorizedAccessException();
        await PermissionPolicy.EnsureAsync(db,id,actor,PermissionArea.AccessManagement,ct);
        return id;
    }
    public async Task<SettingsView> GetSettingsAsync(CancellationToken ct=default)
    {
        var id=await AdminAsync(ct);
        var s=await db.TelegramSettings.AsNoTracking().SingleOrDefaultAsync(x=>x.TenantId==id,ct);
        return s==null?new(false,"","","Video Gönder",false,null,null):new(true,s.BotUsername,s.MiniAppUrl,s.MenuText,s.Enabled,s.VerifiedAtUtc,s.MenuConfiguredAtUtc);
    }
    private static bool ValidToken(string token) => System.Text.RegularExpressions.Regex.IsMatch(token,@"^[0-9]{5,20}:[A-Za-z0-9_-]{20,100}$");
    private static async Task<JsonElement> CallAsync(string token,string method,object? body,CancellationToken ct)
    {
        if(!ValidToken(token))throw new InvalidOperationException("Bot token biçimi geçersiz.");
        try
        {
            using var request=new HttpRequestMessage(HttpMethod.Post,$"https://api.telegram.org/bot{token}/{method}");
            if(body!=null)request.Content=new StringContent(JsonSerializer.Serialize(body),Encoding.UTF8,"application/json");
            using var response=await TelegramHttp.SendAsync(request,ct);
            using var json=JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            if(!response.IsSuccessStatusCode||!json.RootElement.TryGetProperty("ok",out var ok)||!ok.GetBoolean())throw new InvalidOperationException("Telegram isteği kabul edilmedi. Token ve bot ayarlarını kontrol ediniz.");
            return json.RootElement.GetProperty("result").Clone();
        }
        catch(HttpRequestException){throw new InvalidOperationException("Telegram sunucusuna ulaşılamadı.");}
        catch(TaskCanceledException) when(!ct.IsCancellationRequested){throw new InvalidOperationException("Telegram bağlantısı zaman aşımına uğradı.");}
        catch(JsonException){throw new InvalidOperationException("Telegram yanıtı doğrulanamadı.");}
    }
    public async Task SaveSettingsAsync(string token,string appUrl,string menuText,bool enabled,CancellationToken ct=default)
    {
        var id=await AdminAsync(ct);
        await SaveCoreAsync(id,token,appUrl,menuText,enabled,ct);
        AuditHelper.Append(db,tenant,user,"Telegram ayarları kaydedildi","Telegram");
        await db.SaveChangesAsync(ct);
    }
    /// <summary>Trusted host startup only, credentials read from environment; never from client configuration.</summary>
    public async Task BootstrapAsync(string tenantSlug,string token,string appUrl,CancellationToken ct=default)
    {
        var id=await db.Tenants.Where(x=>x.Slug==tenantSlug).Select(x=>x.Id).SingleAsync(ct);
        if(await db.TelegramSettings.AnyAsync(x=>x.TenantId==id,ct))return;
        await SaveCoreAsync(id,token,appUrl,"Video Gönder",true,ct);
        await db.SaveChangesAsync(ct);
    }
    private async Task SaveCoreAsync(Guid id,string token,string appUrl,string menuText,bool enabled,CancellationToken ct)
    {
        var s=await db.TelegramSettings.SingleOrDefaultAsync(x=>x.TenantId==id,ct);
        if (s != null) await db.Entry(s).ReloadAsync(ct);
        var slug=await db.Tenants.Where(x=>x.Id==id).Select(x=>x.Slug).SingleAsync(ct);
        appUrl=appUrl.Trim();menuText=menuText.Trim();
        if (s?.FieldNotificationsSinceUtc != null && (!enabled || s.MiniAppUrl.TrimEnd('/') != appUrl.TrimEnd('/')))
            throw new InvalidOperationException("Botu kapatmadan veya adresi değiştirmeden önce saha bağlantısını kapatın.");
        if(appUrl.Length>500||menuText.Length is <1 or >64)throw new InvalidOperationException("Mini App adresini ve menü metnini kontrol ediniz.");
        if(appUrl.Length>0&&(!Uri.TryCreate(appUrl,UriKind.Absolute,out var uri)||uri.Scheme!="https"||uri.AbsolutePath.TrimEnd('/')!=$"/telegram/{slug}"||!string.IsNullOrEmpty(uri.Query)||!string.IsNullOrEmpty(uri.Fragment)||!string.IsNullOrEmpty(uri.UserInfo)))
            throw new InvalidOperationException($"Mini App için https://alanadınız/telegram/{slug} biçiminde adres giriniz.");
        if(string.IsNullOrWhiteSpace(token))
        {
            if(s==null)throw new InvalidOperationException("Bot token zorunludur.");
            var result=await CallAsync(_protector.Unprotect(s.ProtectedBotToken),"getMe",null,ct);
            if(result.GetProperty("id").GetInt64()!=s.BotId)throw new InvalidOperationException("Bot kimliği değişmiş; yeni token kaydediniz.");
            s.BotUsername=result.GetProperty("username").GetString()??"";s.VerifiedAtUtc=DateTime.UtcNow;
        }
        else
        {
            token=token.Trim();
            var result=await CallAsync(token,"getMe",null,ct);
            var botId=result.GetProperty("id").GetInt64();
            var username=result.GetProperty("username").GetString()??"";
            if (s?.FieldNotificationsSinceUtc != null && s.BotId != botId)
                throw new InvalidOperationException("Botu değiştirmeden önce mevcut saha bağlantısını kapatın.");
            if(await db.TelegramSettings.IgnoreQueryFilters().AnyAsync(x=>x.BotId==botId&&x.TenantId!=id,ct))throw new InvalidOperationException("Bu bot başka bir derneğe bağlı.");
            if(s==null){s=new TelegramSettings{TenantId=id,Code=$"TG-{Guid.NewGuid():N}"};db.TelegramSettings.Add(s);}
            if (s.BotId != botId) { s.WebhookSecretHash = null; s.FieldNotificationsSinceUtc = null; }
            s.ProtectedBotToken=_protector.Protect(token);s.BotId=botId;s.BotUsername=username;s.VerifiedAtUtc=DateTime.UtcNow;s.MenuConfiguredAtUtc=null;
        }
        if(s!.MiniAppUrl!=appUrl||s.MenuText!=menuText)s.MenuConfiguredAtUtc=null;
        s.MiniAppUrl=appUrl;s.MenuText=menuText;s.Enabled=enabled;
    }
    public async Task ConnectMenuAsync(CancellationToken ct=default)
    {
        var id=await AdminAsync(ct);
        var s=await db.TelegramSettings.SingleAsync(x=>x.TenantId==id,ct);
        if(!s.Enabled||string.IsNullOrEmpty(s.MiniAppUrl))throw new InvalidOperationException("Etkin bot ve HTTPS Mini App adresi gereklidir.");
        var token=_protector.Unprotect(s.ProtectedBotToken);
        var accepted = await CallAsync(token,"setChatMenuButton",new{menu_button=new{type="web_app",text=s.MenuText,web_app=new{url=s.MiniAppUrl}}},ct);
        if (accepted.ValueKind != JsonValueKind.True) throw new InvalidOperationException("Telegram menü değişikliğini onaylamadı.");
        s.MenuConfiguredAtUtc=DateTime.UtcNow;
        AuditHelper.Append(db,tenant,user,"Telegram Mini App menüsü doğrulandı","Telegram");await db.SaveChangesAsync(ct);
    }
    public static TelegramIdentity ValidateInitData(string token,string initData,DateTimeOffset now)
    {
        if(string.IsNullOrEmpty(initData)||initData.Length>16000)throw new UnauthorizedAccessException("Telegram oturumu gerekli.");
        try
        {
            var values=new SortedDictionary<string,string>(StringComparer.Ordinal);
            foreach(var item in initData.Split('&'))
            {
                var pair=item.Split('=',2);
                if(pair.Length!=2||!values.TryAdd(System.Net.WebUtility.UrlDecode(pair[0]),System.Net.WebUtility.UrlDecode(pair[1])))throw new UnauthorizedAccessException();
            }
            if(!values.Remove("hash",out var hash)||hash.Length!=64||!values.TryGetValue("auth_date",out var dateString)||!long.TryParse(dateString,out var seconds)||!values.TryGetValue("user",out var rawUser))throw new UnauthorizedAccessException();
            var date=DateTimeOffset.FromUnixTimeSeconds(seconds);
            if(date>now.AddMinutes(1)||date<now.AddMinutes(-30))throw new UnauthorizedAccessException();
            var material=string.Join('\n',values.Select(x=>$"{x.Key}={x.Value}"));
            var key=HMACSHA256.HashData(Encoding.UTF8.GetBytes("WebAppData"),Encoding.UTF8.GetBytes(token));
            var expected=HMACSHA256.HashData(key,Encoding.UTF8.GetBytes(material));
            if(!CryptographicOperations.FixedTimeEquals(expected,Convert.FromHexString(hash)))throw new UnauthorizedAccessException();
            using var j=JsonDocument.Parse(rawUser);var root=j.RootElement;
            var uid=root.GetProperty("id").GetInt64(); if(uid<=0)throw new UnauthorizedAccessException();
            var name=string.Join(" ",new[]{"first_name","last_name"}.Select(x=>root.TryGetProperty(x,out var v)?v.GetString():"").Where(x=>!string.IsNullOrWhiteSpace(x)));
            if(name.Length==0)name="Telegram kullanıcısı";
            var username=root.TryGetProperty("username",out var u)?u.GetString():null;
            return new(uid,name[..Math.Min(name.Length,150)],username is null?null:username[..Math.Min(username.Length,64)],
                root.TryGetProperty("language_code",out var language) && language.GetString()?.StartsWith("en",StringComparison.OrdinalIgnoreCase)==true?"en":"tr");
        }
        catch(Exception e) when(e is FormatException or JsonException or KeyNotFoundException or ArgumentException or InvalidOperationException){throw new UnauthorizedAccessException("Telegram oturumu doğrulanamadı.");}
    }
    public async Task<(Guid TenantId,TelegramIdentity Identity)> AuthenticateUploadAsync(string slug,string initData,CancellationToken ct)
    {
        var id=await db.Tenants.Where(x=>x.Slug==slug&&x.Status==TenantStatus.Active).Select(x=>(Guid?)x.Id).SingleOrDefaultAsync(ct)??throw new UnauthorizedAccessException();
        var s=await db.TelegramSettings.AsNoTracking().SingleOrDefaultAsync(x=>x.TenantId==id&&x.Enabled,ct)??throw new UnauthorizedAccessException();
        return(id,ValidateInitData(_protector.Unprotect(s.ProtectedBotToken),initData,DateTimeOffset.UtcNow));
    }
    public async Task<Guid> StoreVideoAsync(Guid tenantId,TelegramIdentity identity,string filename,byte[] content,string description,CancellationToken ct)
    {
        if(content.Length<16||content.Length>MaxVideoBytes)throw new InvalidOperationException("Video en fazla 50 MB olabilir.");
        var mime=content.AsSpan(4,4).SequenceEqual("ftyp"u8)?"video/mp4":content.AsSpan(0,4).SequenceEqual(new byte[]{0x1A,0x45,0xDF,0xA3})?"video/webm":throw new InvalidOperationException("MP4 veya WebM video seçiniz.");
        if(description.Length>1000)throw new InvalidOperationException("Açıklama en fazla 1000 karakter olabilir.");
        var hash=Convert.ToHexString(SHA256.HashData(content));
        var safe=Path.GetFileName(filename.Replace('\\','/'));if(string.IsNullOrWhiteSpace(safe))safe="video";
        safe=safe[..Math.Min(safe.Length,180)];
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable,ct);
        var existing=await db.TelegramVideos.Where(x=>x.TenantId==tenantId&&x.TelegramUserId==identity.Id&&x.Sha256==hash).Select(x=>(Guid?)x.Id).SingleOrDefaultAsync(ct);
        if(existing.HasValue)return existing.Value;
        var contact=await db.CrmContacts.SingleOrDefaultAsync(x=>x.TenantId==tenantId&&x.TelegramUserId==identity.Id,ct);
        if(contact==null){contact=new CrmContact{TenantId=tenantId,Code=$"CRM-TG-{Guid.NewGuid():N}",ContactName=identity.Name,Organization="Telegram",Owner="Telegram",Stage=CrmStage.InitialContact,TelegramUserId=identity.Id,TelegramUsername=identity.Username,NextFollowUp=DateTime.UtcNow.AddDays(1)};db.CrmContacts.Add(contact);}
        var video=new TelegramVideo{TenantId=tenantId,Code=$"TGV-{Guid.NewGuid():N}",CrmContactId=contact.Id,TelegramUserId=identity.Id,SenderName=identity.Name,SenderUsername=identity.Username,FileName=safe,ContentType=mime,Content=content,Size=content.Length,Sha256=hash,Description=description.Trim()};
        db.TelegramVideos.Add(video);
        db.AuditLogs.Add(new AuditLogEntry{TenantId=tenantId,Actor="Telegram",Action=$"{video.Code} CRM video kaydı oluşturuldu",ModuleLabel="Telegram",Code=$"AUD-{Guid.NewGuid():N}"});
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return video.Id;
    }
    public async Task<List<VideoInfo>> ListVideosAsync(CancellationToken ct=default)
    {
        var id=await AdminAsync(ct);
        return await db.TelegramVideos.AsNoTracking().Where(x=>x.TenantId==id).OrderByDescending(x=>x.CreatedAtUtc).Select(x=>new VideoInfo(x.Id,x.CrmContactId,x.SenderName,x.SenderUsername,x.FileName,x.Size,x.Description,x.Status,x.CreatedAtUtc)).ToListAsync(ct);
    }
    public async Task<TelegramVideo?> GetVideoAsync(Guid videoId,CancellationToken ct=default)
    {
        var id=await AdminAsync(ct);
        return await db.TelegramVideos.AsNoTracking().SingleOrDefaultAsync(x=>x.TenantId==id&&x.Id==videoId,ct);
    }
    public async Task ReviewAsync(Guid videoId,TelegramVideoStatus status,CancellationToken ct=default)
    {
        var id=await AdminAsync(ct);
        if(status is not (TelegramVideoStatus.Reviewed or TelegramVideoStatus.Rejected))throw new InvalidOperationException("Geçersiz inceleme sonucu.");
        var v=await db.TelegramVideos.SingleAsync(x=>x.Id==videoId&&x.TenantId==id,ct);
        v.Status=status;v.ReviewedAtUtc=DateTime.UtcNow;v.ReviewedByUserId=user.UserId;AuditHelper.Append(db,tenant,user,$"{v.Code} video incelemesi kaydedildi","Telegram");await db.SaveChangesAsync(ct);
    }
}
