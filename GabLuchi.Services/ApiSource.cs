using System.Collections.Generic;

namespace GabLuchi.Services;

internal record ApiSource(string Name, string Url, int SuccessCode, bool RequiresAuth = false, IReadOnlyDictionary<string, string>? Headers = null);