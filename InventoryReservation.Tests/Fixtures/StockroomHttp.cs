using System.Net;
using System.Text.RegularExpressions;

namespace InventoryReservation.Tests.Fixtures;

public static partial class StockroomHttp
{
    public static async Task SignInAsync(HttpClient client, string email = StockroomFixture.StaffEmail)
    {
        const string login = "/Identity/Account/Login";
        using var response = await PostFormAsync(client, login, new()
        {
            ["Email"] = email,
            ["Password"] = StockroomFixture.Password
        });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    public static async Task<HttpResponseMessage> PostFormAsync(
        HttpClient client, string path, Dictionary<string, string> fields)
    {
        var token = Token().Match(await client.GetStringAsync(path));
        Assert.True(token.Success, $"Antiforgery token missing from {path}.");
        fields["__RequestVerificationToken"] = WebUtility.HtmlDecode(token.Groups[1].Value);
        using var content = new FormUrlEncodedContent(fields);
        return await client.PostAsync(path, content);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\"[^>]+value=\"([^\"]+)\"")]
    private static partial Regex Token();
}
