using System.Diagnostics;
using System.Security.Cryptography;
using Dernek.Data.Persistence;
using Dernek.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dernek.Web;

internal sealed class FieldMediaWorker(IServiceScopeFactory scopes, ILogger<FieldMediaWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(10));
        while (await timer.WaitForNextTickAsync(ct))
        {
            try { await ProcessAsync(ct); }
            catch (Exception) when (!ct.IsCancellationRequested) { logger.LogWarning("Saha medya kuyruğu işlenemedi."); }
        }
    }

    private async Task ProcessAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<DernekDbContext>();
        var now = DateTime.UtcNow;
        await db.Set<OperationReportExport>().Where(x => x.ExpiresUtc <= now).ExecuteDeleteAsync(ct);
        // Yarım kalan dosyanın sicili korunur. Kullanıcı aynı dosyayı seçerek yeniden başlayabilir.
        await db.Set<FieldMediaPart>().Where(p => db.Set<FieldMedia>().Any(m => m.TenantId == p.TenantId && m.Id == p.MediaId
            && m.State == FieldMediaState.Uploading && m.ExpiryUtc <= now)).ExecuteDeleteAsync(ct);
        var queue = db.Set<FieldMedia>().Where(x => x.State == FieldMediaState.Queued
            || x.State == FieldMediaState.Processing && x.LeaseUntilUtc < now);
        var row = await queue.AsNoTracking().OrderBy(x => x.CreatedAtUtc).FirstOrDefaultAsync(ct);
        if (row == null) return;
        var lease = Guid.NewGuid();
        if (await queue.Where(x => x.TenantId == row.TenantId && x.Id == row.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.State, FieldMediaState.Processing)
            .SetProperty(x => x.LeaseId, lease).SetProperty(x => x.LeaseUntilUtc, now.AddMinutes(5)), ct) == 0) return;
        var owned = db.Set<FieldMedia>().Where(x => x.TenantId == row.TenantId && x.Id == row.Id && x.LeaseId == lease);
        var directory = Path.Combine("/tmp/codex", $"field-media-{lease:N}");
        if (OperatingSystem.IsWindows()) Directory.CreateDirectory(directory);
        else Directory.CreateDirectory(directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        try
        {
            var parts = db.Set<FieldMediaPart>().AsNoTracking().Where(x => x.TenantId == row.TenantId && x.MediaId == row.Id).OrderBy(x => x.Number);
            var input = Path.Combine(directory, "source");
            using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            await using (var stream = File.Create(input))
            {
                await foreach (var bytes in parts.Select(x => x.Bytes).AsAsyncEnumerable().WithCancellation(ct))
                { await stream.WriteAsync(bytes, ct); digest.AppendData(bytes); }
                if (stream.Length != row.ExpectedBytes || Convert.ToHexString(digest.GetHashAndReset()) != row.ExpectedHash)
                    throw new InvalidDataException();
            }
            var video = row.Mime.StartsWith("video/", StringComparison.Ordinal);
            var output = Path.Combine(directory, video ? "review.mp4" : "review.jpg");
            await EncodeAsync(row.Mime, input, output, ct);
            var length = new FileInfo(output).Length;
            if (length is < 1 or >= 52428800) throw new InvalidDataException();
            var bytesOut = await File.ReadAllBytesAsync(output, ct);
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            if (await owned.ExecuteUpdateAsync(s => s.SetProperty(x => x.State, FieldMediaState.Review).SetProperty(x => x.LeaseId, (Guid?)null)
                .SetProperty(x => x.Revision, Guid.NewGuid()), ct) == 0) return;
            db.Add(new FieldMediaFile { TenantId = row.TenantId, MediaId = row.Id, Code = $"MF-{row.Id:N}",
                Mime = video ? "video/mp4" : "image/jpeg", Hash = Convert.ToHexString(SHA256.HashData(bytesOut)), Bytes = bytesOut });
            await db.SaveChangesAsync(ct);
            await parts.ExecuteDeleteAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            db.ChangeTracker.Clear();
            var issue = ex is System.ComponentModel.Win32Exception ? "PROCESSOR_UNAVAILABLE" : "PROCESSING_FAILED";
            await owned.ExecuteUpdateAsync(s => s.SetProperty(x => x.State, FieldMediaState.Failed).SetProperty(x => x.Issue, issue)
                .SetProperty(x => x.LeaseId, (Guid?)null).SetProperty(x => x.Revision, Guid.NewGuid()), ct);
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    private static async Task EncodeAsync(string mime, string input, string output, CancellationToken ct)
    {
        // Yerel, seek edilebilir girdi telefonların moov sonda yazdığı MP4 dosyalarını destekler.
        var start = new ProcessStartInfo("ffmpeg") { UseShellExecute = false, RedirectStandardError = true };
        var demux = mime switch { "image/jpeg" => "mjpeg", "image/png" => "png_pipe", "video/webm" => "matroska", _ => "mov" };
        var video = mime.StartsWith("video/", StringComparison.Ordinal);
        foreach (var arg in new[] { "-hide_banner","-loglevel","error","-nostdin","-protocol_whitelist","file","-f",demux })
            start.ArgumentList.Add(arg);
        if (demux == "mov") foreach (var arg in new[] { "-enable_drefs","0","-use_absolute_path","0" }) start.ArgumentList.Add(arg);
        foreach (var arg in new[] { "-max_pixels","25000000","-threads","1","-i",input,"-map","0:v:0","-sn","-dn","-map_metadata","-1","-map_chapters","-1",
            "-vf","scale=1280:1280:force_original_aspect_ratio=decrease:force_divisible_by=2","-threads","1" }) start.ArgumentList.Add(arg);
        foreach (var arg in video ? new[] { "-map","0:a:0?","-c:a","aac","-b:a","96k","-c:v","libx264","-pix_fmt","yuv420p","-preset","fast","-crf","25","-movflags","+faststart" }
            : new[] { "-frames:v","1","-c:v","mjpeg" }) start.ArgumentList.Add(arg);
        start.ArgumentList.Add("-fs"); start.ArgumentList.Add("52428800"); start.ArgumentList.Add(output);
        using var process = Process.Start(start) ?? throw new IOException();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct); timeout.CancelAfter(TimeSpan.FromMinutes(3));
        using var kill = timeout.Token.Register(() => { try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { } });
        var discard = process.StandardError.BaseStream.CopyToAsync(Stream.Null, timeout.Token);
        await process.WaitForExitAsync(timeout.Token); await discard;
        if (process.ExitCode != 0) throw new InvalidDataException();
    }
}
