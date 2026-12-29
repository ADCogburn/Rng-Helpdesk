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
}
