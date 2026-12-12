using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using GabLuchi.Models;

namespace GabLuchi.Services;

/// <summary>
/// Free fix downloads from fixes.walftech.com (README 2.md §2.4). No license, no account:
/// the gate in front of the files is a three-legged session dance — harvest Cloudflare cookies
/// with a warmup page hit, fetch a fixes token, then redeem a one-use ficha by solving a
/// SHA-256 proof-of-work challenge (difficulty 4, ~65k tries, milliseconds) through gate.php.
/// The ficha is spent on a single fixes_download.php GET. Every request must carry a full
/// browser fingerprint or Cloudflare answers with a managed challenge instead of the file.
/// </summary>
public class WalftechFixService
{
	public const string BaseUrl = "https://fixes.walftech.com";

	private const string ChromeUa = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";

	private static readonly JsonSerializerOptions JsonOpts = new JsonSerializerOptions
	{
		PropertyNameCaseInsensitive = true
	};

	private static readonly string InterimDownloadsFolder = Path.Combine(Path.GetTempPath(), "GabLuchi", "downloads");

	private readonly HttpClient _http;

	private readonly SemaphoreSlim _catalogGate = new SemaphoreSlim(1, 1);

	private WalftechCatalogResponse? _catalog;

	private bool _catalogLoaded;

	private bool _warmedUp;

	/// <summary>Why the last catalog fetch failed — surfaced for diagnostics; null on success.</summary>
	public Exception? LastCatalogError { get; private set; }

	public WalftechFixService()
	{
		// DoH-backed like every other client in the app, plus a cookie jar: Cloudflare's
		// __cf_bm token rides Set-Cookie on the warmup hit and must flow back on every
		// later request, which only happens when the handler owns the container.
		SocketsHttpHandler handler = DohHttp.CreateHandler();
		handler.UseCookies = true;
		handler.CookieContainer = new CookieContainer();
		_http = new HttpClient(handler)
		{
			Timeout = TimeSpan.FromMinutes(3)
		};
		_http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", ChromeUa);
		_http.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "*/*");
		_http.DefaultRequestHeaders.TryAddWithoutValidation("Accept-Language", "en-US,en;q=0.9");
		_http.DefaultRequestHeaders.TryAddWithoutValidation("Origin", BaseUrl);
		_http.DefaultRequestHeaders.TryAddWithoutValidation("Referer", BaseUrl + "/");
		_http.DefaultRequestHeaders.TryAddWithoutValidation("sec-ch-ua", "\"Chromium\";v=\"131\", \"Not?A_Brand\";v=\"24\"");
		_http.DefaultRequestHeaders.TryAddWithoutValidation("sec-ch-ua-mobile", "?0");
		_http.DefaultRequestHeaders.TryAddWithoutValidation("sec-ch-ua-platform", "\"Windows\"");
		_http.DefaultRequestHeaders.TryAddWithoutValidation("Sec-Fetch-Site", "same-origin");
		_http.DefaultRequestHeaders.TryAddWithoutValidation("Sec-Fetch-Mode", "cors");
		_http.DefaultRequestHeaders.TryAddWithoutValidation("Sec-Fetch-Dest", "empty");
	}

	/// <summary>
	/// The 52-game fix catalog, cached for the app's lifetime. Returns null (never throws) when
	/// the site is unreachable or challenged so the caller's merge can degrade to lua.tools-only.
	/// </summary>
	public async Task<WalftechCatalogResponse?> GetCatalogAsync(bool force = false, CancellationToken ct = default)
	{
		if (!force && _catalogLoaded)
		{
			return _catalog;
		}
		await _catalogGate.WaitAsync(ct);
		try
		{
			if (!force && _catalogLoaded)
			{
				return _catalog;
			}
			try
			{
				await EnsureWarmupAsync(ct);
				string token = await GetFixesTokenAsync(ct);
				using HttpResponseMessage res = await _http.GetAsync(BaseUrl + "/fixes_list.php?t=" + Uri.EscapeDataString(token), ct);
				if (!IsChallenge(res) && res.IsSuccessStatusCode)
				{
					WalftechCatalogResponse? catalog = JsonSerializer.Deserialize<WalftechCatalogResponse>(await res.Content.ReadAsStringAsync(ct), JsonOpts);
					if (catalog != null)
					{
						_catalog = catalog;
						_catalogLoaded = true;
						LastCatalogError = null;
					}
					else
					{
						LastCatalogError = new ApiException("Walftech catalog JSON parsed to null.");
					}
				}
				else
				{
					LastCatalogError = new ApiException("Walftech catalog HTTP " + (int)res.StatusCode + (IsChallenge(res) ? " (challenge)" : ""), res.StatusCode);
				}
			}
			catch (Exception ex)
			{
				// A dead catalog is not an error for the Fix view: the merge just skips Walftech.
				LastCatalogError = ex;
			}
			return _catalog;
		}
		finally
		{
			_catalogGate.Release();
		}
	}

	/// <summary>Cached catalog lookup — call <see cref="GetCatalogAsync"/> first.</summary>
	public WalftechGame? FindGame(string appid)
	{
		return _catalog?.Games.FirstOrDefault((WalftechGame g) => g.AppId == appid);
	}

	/// <summary>
	/// Full download chain for one fix zip: warmup → fixes token → challenge → PoW → redeem →
	/// one-use ficha → stream the file with progress. Stages into the shared temp downloads
	/// folder and returns it; the caller decides whether to keep a copy (FixRepository) and
	/// must delete the staged file when done, same contract as the license proxy path.
	/// One automatic retry after a Cloudflare challenge or expired cookie jar.
	/// </summary>
	public async Task<DownloadedFile> DownloadFixAsync(string appid, string? fixId, IProgress<double?>? progress, CancellationToken ct = default)
	{
		for (int attempt = 0; ; attempt++)
		{
			try
			{
				await EnsureWarmupAsync(ct);
				string fixesToken = await GetFixesTokenAsync(ct);
				string ficha = await RedeemAsync(appid, ct);
				string url = BaseUrl + "/fixes_download.php?id=" + Uri.EscapeDataString(appid)
					+ "&token=" + Uri.EscapeDataString(ficha)
					+ "&t=" + Uri.EscapeDataString(fixesToken);
				if (!string.IsNullOrEmpty(fixId))
				{
					url = url + "&fix_id=" + Uri.EscapeDataString(fixId);
				}
				using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Get, url);
				using HttpResponseMessage res = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
				if (IsChallenge(res) || res.StatusCode == HttpStatusCode.Forbidden)
				{
					if (attempt == 0)
					{
						// Cookies went stale or Cloudflare raised a challenge: start the
						// session over once instead of burning the whole ladder.
						_warmedUp = false;
						continue;
					}
					throw new ApiException("Walftech is showing a Cloudflare challenge instead of the fix.", res.StatusCode);
				}
				if (!res.IsSuccessStatusCode)
				{
					throw new ApiException("Walftech refused the fix download (" + (int)res.StatusCode + ").", res.StatusCode);
				}
				string? mediaType = res.Content.Headers.ContentType?.MediaType;
				if (mediaType != null && mediaType.Contains("html", StringComparison.OrdinalIgnoreCase))
				{
					if (attempt == 0)
					{
						_warmedUp = false;
						continue;
					}
					throw new ApiException("Walftech answered with a challenge page instead of the fix.", res.StatusCode);
				}
				return await StageAsync(res, appid, progress, ct);
			}
			catch (HttpRequestException) when (attempt == 0)
			{
				_warmedUp = false;
			}
			catch (ApiException ex) when (attempt == 0 && ex.Status == HttpStatusCode.Forbidden)
			{
				// gate.php or the token endpoint challenged mid-chain: rebuild the session once.
				_warmedUp = false;
			}
		}
	}

	/// <summary>
	/// First hit against the site: a plain page GET that parks the __cf_bm cookie in the jar.
	/// Without it every POST to gate.php comes back as a managed challenge.
	/// </summary>
	private async Task EnsureWarmupAsync(CancellationToken ct)
	{
		if (_warmedUp)
		{
			return;
		}
		using HttpResponseMessage res = await _http.GetAsync(BaseUrl + "/", ct);
		if (!res.IsSuccessStatusCode && !IsChallenge(res))
		{
			throw new ApiException("Walftech warmup failed (" + (int)res.StatusCode + ").", res.StatusCode);
		}
		_warmedUp = res.IsSuccessStatusCode;
		if (!_warmedUp)
		{
			throw new ApiException("Walftech is holding a Cloudflare challenge.", res.StatusCode);
		}
	}

	private async Task<string> GetFixesTokenAsync(CancellationToken ct)
	{
		using HttpResponseMessage res = await _http.GetAsync(BaseUrl + "/fixes_token.php", ct);
		if (IsChallenge(res))
		{
			throw new ApiException("Walftech raised a Cloudflare challenge on the token request.", res.StatusCode);
		}
		if (!res.IsSuccessStatusCode)
		{
			throw new ApiException("Walftech token request failed (" + (int)res.StatusCode + ").", res.StatusCode);
		}
		TokenResponse? body = JsonSerializer.Deserialize<TokenResponse>(await res.Content.ReadAsStringAsync(ct), JsonOpts);
		if (body?.Ok != true || string.IsNullOrEmpty(body.Token))
		{
			throw new ApiException("Walftech token request was rejected.");
		}
		return body.Token;
	}

	/// <summary>
	/// challenge → solve → redeem: trades a proof-of-work nonce for a one-use ficha scoped
	/// to this appid. The site's 20s download cooldown is localStorage-only, so there is
	/// nothing to wait for between calls.
	/// </summary>
	private async Task<string> RedeemAsync(string appid, CancellationToken ct)
	{
		ChallengeResponse? challenge = await PostGateAsync("{\"action\":\"challenge\"}", ct);
		if (challenge?.Ok != true || string.IsNullOrEmpty(challenge.Challenge))
		{
			throw new ApiException("Walftech challenge request failed.");
		}
		int difficulty = challenge.Difficulty > 0 ? challenge.Difficulty : 4;
		string? nonce = await Task.Run(() => SolvePow(challenge.Challenge!, difficulty), ct);
		if (nonce == null)
		{
			throw new ApiException("Walftech proof-of-work did not solve in time.");
		}
		string body = JsonSerializer.Serialize(new
		{
			action = "redeem",
			id = appid,
			challenge = challenge.Challenge,
			nonce,
			turnstile = ""
		});
		RedeemResponse? redeem = JsonSerializer.Deserialize<RedeemResponse>(await PostJsonRawAsync(body, ct), JsonOpts);
		if (redeem?.Ok != true || string.IsNullOrEmpty(redeem.Token))
		{
			throw new ApiException("Walftech redeem was rejected.");
		}
		return redeem.Token;
	}

	private async Task<ChallengeResponse?> PostGateAsync(string body, CancellationToken ct)
	{
		return JsonSerializer.Deserialize<ChallengeResponse>(await PostJsonRawAsync(body, ct), JsonOpts);
	}

	private async Task<string> PostJsonRawAsync(string body, CancellationToken ct)
	{
		using StringContent content = new StringContent(body, Encoding.UTF8, "application/json");
		using HttpResponseMessage res = await _http.PostAsync(BaseUrl + "/gate.php", content, ct);
		if (IsChallenge(res))
		{
			throw new ApiException("Walftech raised a Cloudflare challenge on gate.php.", res.StatusCode);
		}
		if (!res.IsSuccessStatusCode)
		{
			throw new ApiException("Walftech gate refused the request (" + (int)res.StatusCode + ").", res.StatusCode);
		}
		return await res.Content.ReadAsStringAsync(ct);
	}

	/// <summary>
	/// Finds a nonce whose SHA-256("<challenge>:<nonce>") starts with <paramref name="difficulty"/>
	/// hex zeros. Difficulty 4 averages ~65k hashes — a few milliseconds, but still run off the
	/// UI thread by the caller via Task.Run.
	/// </summary>
	private static string? SolvePow(string challenge, int difficulty)
	{
		string target = new string('0', difficulty);
		byte[] prefix = Encoding.ASCII.GetBytes(challenge + ":");
		for (int nonce = 0; nonce < 20_000_000; nonce++)
		{
			string nonceText = nonce.ToString();
			byte[] buffer = new byte[prefix.Length + nonceText.Length];
			Buffer.BlockCopy(prefix, 0, buffer, 0, prefix.Length);
			Encoding.ASCII.GetBytes(nonceText, 0, nonceText.Length, buffer, prefix.Length);
			if (Convert.ToHexString(SHA256.HashData(buffer)).StartsWith(target, StringComparison.Ordinal))
			{
				return nonceText;
			}
		}
		return null;
	}

	private static async Task<DownloadedFile> StageAsync(HttpResponseMessage res, string appid, IProgress<double?>? progress, CancellationToken ct)
	{
		string fileName = res.Content.Headers.ContentDisposition?.FileName?.Trim('"') ?? appid + "_walftech_fix.zip";
		foreach (char invalid in Path.GetInvalidFileNameChars())
		{
			fileName = fileName.Replace(invalid, '_');
		}
		Directory.CreateDirectory(InterimDownloadsFolder);
		string filePath = Path.Combine(InterimDownloadsFolder, fileName);
		long? total = res.Content.Headers.ContentLength;
		await using (Stream src = await res.Content.ReadAsStreamAsync(ct))
		{
			await using (FileStream dst = File.Create(filePath))
			{
				byte[] buffer = new byte[81920];
				long written = 0L;
				while (true)
				{
					int read = await src.ReadAsync(buffer, ct);
					if (read <= 0)
					{
						break;
					}
					await dst.WriteAsync(buffer.AsMemory(0, read), ct);
					written += read;
					progress?.Report((total.HasValue && total.GetValueOrDefault() > 0) ? new double?((double)written / (double)total.Value) : ((double?)null));
				}
			}
		}
		return new DownloadedFile(filePath, fileName);
	}

	private static bool IsChallenge(HttpResponseMessage res)
	{
		return res.StatusCode == HttpStatusCode.Forbidden
			|| (res.StatusCode == HttpStatusCode.ServiceUnavailable && res.Headers.Contains("cf-ray"));
	}

	private sealed class TokenResponse
	{
		[JsonPropertyName("ok")]
		public bool Ok { get; set; }

		[JsonPropertyName("token")]
		public string? Token { get; set; }
	}

	private sealed class ChallengeResponse
	{
		[JsonPropertyName("ok")]
		public bool Ok { get; set; }

		[JsonPropertyName("challenge")]
		public string? Challenge { get; set; }

		[JsonPropertyName("difficulty")]
		public int Difficulty { get; set; }
	}

	private sealed class RedeemResponse
	{
		[JsonPropertyName("ok")]
		public bool Ok { get; set; }

		[JsonPropertyName("token")]
		public string? Token { get; set; }
	}
}
