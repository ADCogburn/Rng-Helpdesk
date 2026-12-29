using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;
using RngHelpdesk.Contracts.Events;
using RngHelpdesk.Infrastructure.Persistence.Events;

namespace RngHelpdesk.Operations.Tests.Events;

public class HttpWomClientTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
    private static readonly WomCompetitionSpec Spec = new("Race", ["cooking", "fishing"], Start, Start.AddDays(1), ["Alpha"]);

    private sealed class Handler(string answer) : HttpMessageHandler
    {
        public Uri? Url { get; private set; }
        public JsonNode? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Url = request.RequestUri;
            Body = request.Content is null ? null : JsonNode.Parse(await request.Content.ReadAsStringAsync(ct));
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(answer, Encoding.UTF8, "application/json") };
        }
    }

    private static HttpWomClient Client(Handler handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("https://wom.test/v2/") }, Options.Create(new WomOptions()));

    private const string Details = """
        {"participations":[{"player":{"username":"alpha"},"deltas":[
          {"metric":"total","values":{"gained":500}},
          {"metric":"cooking","values":{"gained":300}},
          {"metric":"fishing","values":{"gained":200}}]}]}
        """;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CreateAndEdit_SendOnlyTheMetricsList(bool edit)
    {
        var handler = new Handler("""{"competition":{"id":7},"verificationCode":"code"}""");

        if (edit) await Client(handler).EditAsync(7, "code", Spec);
        else await Client(handler).CreateAsync(Spec);

        Assert.Equal(["cooking", "fishing"], handler.Body!["metrics"]!.AsArray().Select(m => m!.GetValue<string>()));
        Assert.Null(handler.Body["metric"]);
    }

    [Fact]
    public async Task GetParticipations_AsksForTheMetricsAndSumsThem()
    {
        var handler = new Handler(Details);

        var p = Assert.Single(await Client(handler).GetParticipationsAsync(7, ["cooking", "fishing"]));

        Assert.Equal("/v2/competitions/7?metrics=cooking&metrics=fishing", handler.Url!.PathAndQuery);
        Assert.Equal(500, p.Gained);
        Assert.Equal(300, p.GainedByMetric!["cooking"]);
    }

    [Fact]
    public async Task GetParticipations_MetricMissing_Throws()
    {
        await Assert.ThrowsAsync<WomException>(() => Client(new Handler(Details)).GetParticipationsAsync(7, ["cooking", "mining"]));
    }

    /// <summary>Accepts one verification code, as Wise Old Man does.</summary>
    private sealed class CodeHandler(string accepted, string refusal = "INCORRECT_VERIFICATION_CODE") : HttpMessageHandler
    {
        public List<string> Codes { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var code = JsonNode.Parse(await request.Content!.ReadAsStringAsync(ct))!["verificationCode"]!.GetValue<string>();
            Codes.Add(code);
            return code == accepted
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}") }
                : new HttpResponseMessage(HttpStatusCode.Forbidden)
                {
                    Content = new StringContent($$"""{"code":"{{refusal}}","message":"refused"}""")
                };
        }
    }

    private static Task Change(CodeHandler handler, string action, bool group = true)
    {
        var options = group ? new WomOptions { GroupId = 1, GroupVerificationCode = "group" } : new WomOptions();
        var client = new HttpWomClient(new HttpClient(handler) { BaseAddress = new Uri("https://wom.test/v2/") }, Options.Create(options));
        return action switch
        {
            "edit" => client.EditAsync(7, "own", Spec),
            "delete" => client.DeleteAsync(7, "own"),
            _ => client.UpdateAllAsync(7, "own")
        };
    }

    [Theory]
    [InlineData("edit")]
    [InlineData("delete")]
    [InlineData("refresh")]
    public async Task Change_GroupLinked_SendsTheGroupCode(string action)
    {
        var handler = new CodeHandler("group");
        await Change(handler, action);
        Assert.Equal(["group"], handler.Codes);
    }

    [Theory]
    [InlineData("edit")]
    [InlineData("delete")]
    [InlineData("refresh")]
    public async Task Change_GroupCodeRefused_FallsBackToTheStoredCode(string action)
    {
        var handler = new CodeHandler("own");
        await Change(handler, action);
        Assert.Equal(["group", "own"], handler.Codes);
    }

    [Fact]
    public async Task Change_NotGroupLinked_SendsTheStoredCode()
    {
        var handler = new CodeHandler("own");
        await Change(handler, "edit", group: false);
        Assert.Equal(["own"], handler.Codes);
    }

    [Fact]
    public async Task Change_OtherRefusal_IsNotRetried()
    {
        var handler = new CodeHandler("none", "OPTED_OUT_PARTICIPANTS_FOUND");
        var ex = await Assert.ThrowsAnyAsync<WomException>(() => Change(handler, "edit"));
        Assert.Equal("Wise Old Man answered 403: refused", ex.Message);
        Assert.Equal(["group"], handler.Codes);
    }

    [Fact]
    public async Task Change_BothCodesRefused_Throws()
    {
        var ex = await Assert.ThrowsAnyAsync<WomException>(() => Change(new CodeHandler("none"), "delete"));
        Assert.Equal("Wise Old Man answered 403: refused", ex.Message);
    }
}
