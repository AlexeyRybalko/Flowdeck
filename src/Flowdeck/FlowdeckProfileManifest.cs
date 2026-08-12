using System;
using System.Collections.Generic;

namespace Flowdeck;

public sealed class FlowdeckProfileManifest
{
	public int SchemaVersion { get; set; } = 1;
	public string Product { get; set; } = "Flowdeck";
	public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
	public Dictionary<string, string> Sha256 { get; set; } = new();
}
