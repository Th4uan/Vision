using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;

#if ANDROID
using Android.Content;
using Android.OS;
#endif

namespace Vision.Mobile.Services;

public sealed record UpdateInfo(Version Version, string Url, long Size);

public static partial class UpdateService
{
    public const string AutoCheckKey = "update_auto";
    public const string SkippedKey = "update_skipped";
    private const string LastCheckKey = "update_last_check";
    private const string ReleasesUrl = "https://api.github.com/repos/adamosmanski/Vision/releases?per_page=10";
    private static readonly TimeSpan CheckInterval = TimeSpan.FromDays(1);
    private static readonly HttpClient Http = CreateClient();

    public static Version Current =>
        Version.TryParse(AppInfo.Current.VersionString, out var version) ? version : new Version(0, 0, 0);

    public static bool IsCheckDue =>
        DateTime.UtcNow - new DateTime(Preferences.Default.Get(LastCheckKey, 0L), DateTimeKind.Utc) > CheckInterval;

    public static async Task<UpdateInfo?> CheckAsync(CancellationToken ct)
    {
        Preferences.Default.Set(LastCheckKey, DateTime.UtcNow.Ticks);
        await using var stream = await Http.GetStreamAsync(ReleasesUrl, ct);
        using var json = await JsonDocument.ParseAsync(stream, cancellationToken: ct);

        foreach (var release in json.RootElement.EnumerateArray())
        {
            if (release.GetProperty("draft").GetBoolean() || release.GetProperty("prerelease").GetBoolean()) continue;

            foreach (var asset in release.GetProperty("assets").EnumerateArray())
            {
                var match = ApkName().Match(asset.GetProperty("name").GetString() ?? string.Empty);
                if (!match.Success || !Version.TryParse(match.Groups[1].Value, out var version)) continue;

                return version > Current
                    ? new UpdateInfo(version, asset.GetProperty("browser_download_url").GetString()!, asset.GetProperty("size").GetInt64())
                    : null;
            }
        }

        return null;
    }

    public static async Task<string> DownloadAsync(UpdateInfo update, IProgress<double> progress, CancellationToken ct)
    {
        var folder = Path.Combine(FileSystem.CacheDirectory, "updates");
        if (Directory.Exists(folder))
            Directory.Delete(folder, recursive: true);
        Directory.CreateDirectory(folder);
        var file = Path.Combine(folder, $"Vision-{update.Version}.apk");

        using var response = await Http.GetAsync(update.Url, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();
        long total = response.Content.Headers.ContentLength ?? update.Size;

        await using (var source = await response.Content.ReadAsStreamAsync(ct))
        await using (var target = File.Create(file))
        {
            var buffer = new byte[81920];
            long done = 0;
            int read;
            while ((read = await source.ReadAsync(buffer, ct)) > 0)
            {
                await target.WriteAsync(buffer.AsMemory(0, read), ct);
                done += read;
                if (total > 0) progress.Report((double)done / total);
            }
        }

        return file;
    }

    public static bool CanInstall
    {
        get
        {
#if ANDROID
            if (Build.VERSION.SdkInt < BuildVersionCodes.O) return true;
            return Android.App.Application.Context.PackageManager?.CanRequestPackageInstalls() == true;
#else
            return false;
#endif
        }
    }

    public static void OpenInstallPermission()
    {
#if ANDROID
        var context = Android.App.Application.Context;
        var intent = new Intent(Android.Provider.Settings.ActionManageUnknownAppSources,
            Android.Net.Uri.Parse("package:" + context.PackageName));
        intent.AddFlags(ActivityFlags.NewTask);
        context.StartActivity(intent);
#endif
    }

    public static void Install(string file)
    {
#if ANDROID
        var context = Android.App.Application.Context;
        var uri = AndroidX.Core.Content.FileProvider.GetUriForFile(context, context.PackageName + ".fileprovider", new Java.IO.File(file));
        var intent = new Intent(Intent.ActionView);
        intent.SetDataAndType(uri, "application/vnd.android.package-archive");
        intent.AddFlags(ActivityFlags.GrantReadUriPermission | ActivityFlags.NewTask);
        context.StartActivity(intent);
#endif
    }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Vision", AppInfo.Current.VersionString));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        return client;
    }

    [GeneratedRegex(@"^Vision-(\d+\.\d+\.\d+)\.apk$", RegexOptions.IgnoreCase)]
    private static partial Regex ApkName();
}
