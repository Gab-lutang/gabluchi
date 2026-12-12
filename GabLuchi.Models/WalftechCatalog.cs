using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace GabLuchi.Models;

/// <summary>
/// Catalog returned by fixes.walftech.com/fixes_list.php?t=&lt;token&gt;: every game the site
/// serves a fix for, each with one or more downloadable fix entries.
/// </summary>
public class WalftechCatalogResponse
{
	[JsonPropertyName("games")]
	public List<WalftechGame> Games { get; set; } = new List<WalftechGame>();
}

public class WalftechGame
{
	[JsonPropertyName("appid")]
	public string AppId { get; set; } = "";

	[JsonPropertyName("nombre")]
	public string Nombre { get; set; } = "";

	[JsonPropertyName("imagen")]
	public string? Imagen { get; set; }

	[JsonPropertyName("fixes")]
	public List<WalftechFixEntry> Fixes { get; set; } = new List<WalftechFixEntry>();
}

public class WalftechFixEntry
{
	[JsonPropertyName("id")]
	public string Id { get; set; } = "";

	[JsonPropertyName("file")]
	public string? File { get; set; }

	/// <summary>bypass | online | other</summary>
	[JsonPropertyName("tag")]
	public string? Tag { get; set; }

	[JsonPropertyName("size")]
	public string? Size { get; set; }

	[JsonPropertyName("title")]
	public string? Title { get; set; }

	[JsonPropertyName("description")]
	public string? Description { get; set; }

	[JsonPropertyName("instructions")]
	public string? Instructions { get; set; }

	[JsonPropertyName("updated_at")]
	public string? UpdatedAt { get; set; }

	[JsonPropertyName("available")]
	public bool Available { get; set; } = true;
}
