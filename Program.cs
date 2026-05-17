using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace QuickSheetLeetCode;

static class Program
{
    static List<ProblemInfo>? _problemCache;
    static DateTime _cacheTime = DateTime.MinValue;
    static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(60);

    static readonly CookieContainer Cookies = new();
    static readonly HttpClient Http = new(new HttpClientHandler { CookieContainer = Cookies })
    {
        Timeout = TimeSpan.FromSeconds(15),
        DefaultRequestHeaders = { { "User-Agent", "QuickSheet/1.0" } }
    };
    static bool _bootstrapped;

    static void Main()
    {
        Console.OutputEncoding = Encoding.UTF8;

        string? line;
        while ((line = Console.ReadLine()) != null)
        {
            line = line.Trim();
            if (string.IsNullOrEmpty(line)) continue;
            try
            {
                var msg = JsonNode.Parse(line);
                if (msg == null) continue;

                string type = msg["type"]?.GetValue<string>() ?? "";

                if (type == "init")
                {
                    Console.WriteLine(JsonSerializer.Serialize(new
                    {
                        type = "register",
                        prefix = "lc:",
                        width = 3,
                        height = 15
                    }));
                }
                else if (type == "activate")
                {
                    var paramsNode = msg["params"] as JsonArray;
                    string param = paramsNode?.Count > 0
                        ? paramsNode[0]?.GetValue<string>() ?? ""
                        : (msg["params"]?.GetValue<string>() ?? "");

                    var cells = HandleCommand(param.Trim());
                    foreach (var cell in cells)
                    {
                        Console.WriteLine(JsonSerializer.Serialize(new
                        {
                            type = "write",
                            id = Guid.NewGuid().ToString("N")[..8],
                            r = cell.Row,
                            c = cell.Col,
                            v = cell.Value
                        }));
                    }
                }
            }
            catch { /* Malformed input — ignore */ }
        }
    }

    record CellOutput(int Row, int Col, string Value);
    record ProblemInfo(int Number, string Slug, string Title, string Difficulty, double AcceptanceRate);

    static List<CellOutput> HandleCommand(string param)
    {
        if (string.IsNullOrEmpty(param) || param == "help" || param == "?")
            return UsageRows();

        if (param == "daily")
            return GetDailyChallenge();

        if (param.StartsWith("stats ", StringComparison.OrdinalIgnoreCase))
            return GetUserStats(param[6..].Trim());

        if (int.TryParse(param, out int num))
            return GetProblemByNumber(num);

        return GetProblemBySlug(param);
    }

    // Bootstrap cookies (grab csrftoken from leetcode.com home)
    static void Bootstrap()
    {
        if (_bootstrapped) return;
        try
        {
            var req = new HttpRequestMessage(HttpMethod.Get, "https://leetcode.com/");
            req.Headers.Add("Accept", "text/html");
            Http.Send(req).Content.ReadAsStringAsync().GetAwaiter().GetResult();
            _bootstrapped = true;
        }
        catch { _bootstrapped = true; /* proceed without cookies */ }
    }

    static string? GetCsrf()
    {
        Bootstrap();
        var cookies = Cookies.GetCookies(new Uri("https://leetcode.com"));
        return cookies["csrftoken"]?.Value;
    }

    static JsonNode? GraphQL(string queryJson)
    {
        string? csrf = GetCsrf();
        var req = new HttpRequestMessage(HttpMethod.Post, "https://leetcode.com/graphql");
        req.Headers.Add("Referer", "https://leetcode.com");
        req.Headers.Add("Origin", "https://leetcode.com");
        if (csrf != null) req.Headers.Add("x-csrftoken", csrf);
        req.Content = new StringContent(queryJson, Encoding.UTF8, "application/json");
        var resp = Http.Send(req);
        var body = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
        return JsonNode.Parse(body)?["data"];
    }

    static List<CellOutput> GetDailyChallenge()
    {
        try
        {
            var data = GraphQL(@"{""query"":""{ activeDailyCodingChallengeQuestion { date link question { questionFrontendId title difficulty acRate } } }""}");
            var q = data?["activeDailyCodingChallengeQuestion"];
            if (q == null) return ErrorRow("Daily challenge unavailable");

            string date = q["date"]?.GetValue<string>() ?? "?";
            string link = "https://leetcode.com" + (q["link"]?.GetValue<string>() ?? "");
            var ques = q["question"];
            string num = ques?["questionFrontendId"]?.GetValue<string>() ?? "?";
            string title = ques?["title"]?.GetValue<string>() ?? "?";
            string diff = ques?["difficulty"]?.GetValue<string>() ?? "?";
            double acc = ques?["acRate"]?.GetValue<double>() ?? 0;

            return [
                new(0, 0, $"📅 Daily — {date}"),
                new(1, 0, $"#{num}"),
                new(1, 1, title),
                new(1, 2, DiffLabel(diff)),
                new(2, 0, $"Acceptance: {acc:F1}%"),
                new(3, 0, link),
            ];
        }
        catch (Exception e)
        {
            return ErrorRow($"Error: {e.Message}");
        }
    }

    static List<CellOutput> GetProblemByNumber(int number)
    {
        var problems = GetProblemsCache();
        var p = problems?.FirstOrDefault(x => x.Number == number);
        if (p == null) return ErrorRow($"Problem #{number} not found");
        return ProblemRows(p);
    }

    static List<CellOutput> GetProblemBySlug(string slug)
    {
        var problems = GetProblemsCache();
        var p = problems?.FirstOrDefault(x =>
            string.Equals(x.Slug, slug, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(x.Title, slug, StringComparison.OrdinalIgnoreCase));
        if (p == null) return ErrorRow($"Problem '{slug}' not found");
        return ProblemRows(p);
    }

    static List<CellOutput> ProblemRows(ProblemInfo p) =>
    [
        new(0, 0, $"#{p.Number}"),
        new(0, 1, p.Title),
        new(0, 2, DiffLabel(p.Difficulty)),
        new(1, 0, $"Acceptance: {p.AcceptanceRate:F1}%"),
        new(2, 0, $"https://leetcode.com/problems/{p.Slug}/"),
    ];

    static List<CellOutput> GetUserStats(string username)
    {
        try
        {
            string q = $@"{{""query"":""{{ matchedUser(username: \""{username}\"") {{ username profile {{ realName ranking }} submitStats {{ acSubmissionNum {{ difficulty count }} }} }} }}"" }}";
            var data = GraphQL(q);
            var user = data?["matchedUser"];
            if (user == null) return ErrorRow($"User '{username}' not found or private");

            string name = user["profile"]?["realName"]?.GetValue<string>() ?? "";
            int ranking = user["profile"]?["ranking"]?.GetValue<int>() ?? 0;
            var stats = user["submitStats"]?["acSubmissionNum"] as JsonArray;

            int easy = 0, medium = 0, hard = 0, total = 0;
            if (stats != null)
            {
                foreach (var s in stats)
                {
                    string d = s?["difficulty"]?.GetValue<string>() ?? "";
                    int c = s?["count"]?.GetValue<int>() ?? 0;
                    switch (d)
                    {
                        case "Easy":   easy   = c; break;
                        case "Medium": medium = c; break;
                        case "Hard":   hard   = c; break;
                        case "All":    total  = c; break;
                    }
                }
            }

            var rows = new List<CellOutput>
            {
                new(0, 0, $"👤 {username}"),
            };
            if (!string.IsNullOrEmpty(name))
                rows.Add(new(0, 1, name));
            if (ranking > 0)
                rows.Add(new(0, 2, $"Rank #{ranking:N0}"));

            rows.AddRange([
                new(1, 0, $"Total solved: {total}"),
                new(2, 0, $"🟢 Easy:   {easy}"),
                new(2, 1, $"🟡 Medium: {medium}"),
                new(2, 2, $"🔴 Hard:   {hard}"),
                new(3, 0, $"https://leetcode.com/{username}/"),
            ]);
            return rows;
        }
        catch (Exception e)
        {
            return ErrorRow($"Error: {e.Message}");
        }
    }

    // Fetch & cache the public problem list
    static List<ProblemInfo>? GetProblemsCache()
    {
        if (_problemCache != null && DateTime.UtcNow - _cacheTime < CacheTtl)
            return _problemCache;

        try
        {
            Bootstrap();
            var req = new HttpRequestMessage(HttpMethod.Get, "https://leetcode.com/api/problems/all/");
            req.Headers.Add("Referer", "https://leetcode.com");
            var resp = Http.Send(req);
            var body = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
            var root = JsonNode.Parse(body);
            var pairs = root?["stat_status_pairs"] as JsonArray;
            if (pairs == null) return null;

            _problemCache = [];
            foreach (var p in pairs)
            {
                var stat = p?["stat"];
                var diff = p?["difficulty"];
                if (stat == null) continue;

                int n = stat["frontend_question_id"]?.GetValue<int>() ?? 0;
                string slug = stat["question__title_slug"]?.GetValue<string>() ?? "";
                string title = stat["question__title"]?.GetValue<string>() ?? "";
                int lv = diff?["level"]?.GetValue<int>() ?? 0;
                string diffStr = lv switch { 1 => "Easy", 2 => "Medium", 3 => "Hard", _ => "?" };
                double acs = stat["total_acs"]?.GetValue<double>() ?? 0;
                double sub = Math.Max(1, stat["total_submitted"]?.GetValue<double>() ?? 1);
                double accRate = acs / sub * 100;

                if (n > 0)
                    _problemCache.Add(new(n, slug, title, diffStr, accRate));
            }
            _cacheTime = DateTime.UtcNow;
        }
        catch { }

        return _problemCache;
    }

    static string DiffLabel(string diff) => diff switch
    {
        "Easy"   => "🟢 Easy",
        "Medium" => "🟡 Medium",
        "Hard"   => "🔴 Hard",
        _        => diff
    };

    static List<CellOutput> ErrorRow(string msg) => [new(0, 0, $"⚠ {msg}")];

    static List<CellOutput> UsageRows() =>
    [
        new(0, 0, "📚 QuickSheet LeetCode"),
        new(1, 0, "Usage: lc: <command>"),
        new(2, 0, ""),
        new(3, 0, "Commands:"),
        new(4, 0, "  lc: daily          — today's daily challenge"),
        new(5, 0, "  lc: <number>       — problem by number (e.g. lc: 1)"),
        new(6, 0, "  lc: <slug>         — problem by slug"),
        new(7, 0, "  lc: stats <user>   — user solve statistics"),
        new(8, 0, "  lc: help           — this help text"),
    ];
}
