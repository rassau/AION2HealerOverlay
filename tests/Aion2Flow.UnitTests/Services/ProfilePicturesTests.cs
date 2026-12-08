using System.Net;
using Cloris.Aion2Flow.Services;

namespace Cloris.Aion2Flow.Tests.Services;

// The MVP frame's character pictures (ProfilePictures) from a stand-in for the official website: each character asked for
// once, one after another, only global servers' characters; a picture that doesn't come stays missing. Made-up numbers.
public sealed class ProfilePicturesTests
{
    // Server 2305 (0x0901, EU), id 0x12345.
    private const long Abcd = 0x0901_0000_0001_2345, Efgh = 0x0901_0000_0001_2346;

    // The address has the server and the whole number in decimal; asked again (also while the first is on its way), nothing
    // more is asked. The picture is kept as it came and Loaded tells it once per picture.
    [Fact]
    public async Task Asks_Each_Character_Once_At_Its_Address()
    {
        var website = new FakeWebsite(static _ => HttpStatusCode.OK);
        using var http = new HttpClient(website);
        var pictures = new ProfilePictures(http, static () => TimeSpan.Zero);
        var loaded = 0;
        pictures.Loaded += () => Interlocked.Increment(ref loaded);

        pictures.Request(Abcd);
        pictures.Request(Abcd);
        pictures.Request(Efgh);
        await pictures.Pending;
        pictures.Request(Abcd);
        await pictures.Pending;

        Assert.Equal("https://profileimg.plaync.com/game_profile_images/aion2global/images?gameServerKey=2305&charKey=648799821318136645", ProfilePictures.UrlOf(Abcd));
        Assert.Equal([ProfilePictures.UrlOf(Abcd), ProfilePictures.UrlOf(Efgh)], website.Requests);
        Assert.Equal(FakeWebsite.Picture, pictures.Get(Abcd));
        Assert.Equal(2, loaded);
    }

    // No request for a number that is no character's (a group's: bits 32-47 set; 0), nor for a character of a server that
    // isn't global (1001).
    [Fact]
    public async Task Skips_Numbers_That_Are_No_Global_Character()
    {
        var website = new FakeWebsite(static _ => HttpStatusCode.OK);
        using var http = new HttpClient(website);
        var pictures = new ProfilePictures(http, static () => TimeSpan.Zero);

        foreach (var number in (long[])[0x0901_0001_0001_2345, 0, 0x03E9_0000_0000_1001])
            pictures.Request(number);
        await pictures.Pending;

        Assert.Empty(website.Requests);
        Assert.Null(pictures.Get(0x03E9_0000_0000_1001));
    }

    // Not found, an empty answer or no answer at all (the request failing): no picture and no Loaded, nothing thrown, and the
    // next character is still asked for.
    [Fact]
    public async Task A_Failed_Answer_Leaves_No_Picture()
    {
        var answers = new Queue<HttpStatusCode?>([HttpStatusCode.NotFound, HttpStatusCode.NoContent, null, HttpStatusCode.OK]);
        var website = new FakeWebsite(_ => answers.Dequeue());
        using var http = new HttpClient(website);
        var pictures = new ProfilePictures(http, static () => TimeSpan.Zero);
        var loaded = 0;
        pictures.Loaded += () => Interlocked.Increment(ref loaded);
        long[] numbers = [Abcd, Efgh, 0x0901_0000_0001_2347, 0x0901_0000_0001_2348];

        foreach (var number in numbers)
            pictures.Request(number);
        await pictures.Pending;

        Assert.Equal(4, website.Requests.Count);
        Assert.Equal([false, false, false, true], numbers.Select(number => pictures.Get(number) is not null));
        Assert.Equal(1, loaded);
    }

    // Paused (the pictures not wanted any more) while two wait in the queue, the first in its pause: neither is asked, and
    // once wanted again a character is asked anew.
    [Fact]
    public async Task Nothing_Waiting_Is_Asked_Once_Paused()
    {
        var website = new FakeWebsite(static _ => HttpStatusCode.OK);
        using var http = new HttpClient(website);
        using var pause = new ManualResetEventSlim();
        var pictures = new ProfilePictures(http, () =>
        {
            pause.Wait(10_000);
            return TimeSpan.Zero;
        });

        pictures.Request(Abcd);
        pictures.Request(Efgh);
        pictures.Paused = true;
        pause.Set();
        await pictures.Pending;

        Assert.Empty(website.Requests);
        Assert.Null(pictures.Get(Abcd));

        pictures.Paused = false;
        pictures.Request(Abcd);
        await pictures.Pending;
        Assert.Equal([ProfilePictures.UrlOf(Abcd)], website.Requests);
        Assert.Equal(FakeWebsite.Picture, pictures.Get(Abcd));
    }

    // The website's stand-in: every address asked for; the answer by the address (null: the request fails), with a few bytes
    // for a picture unless it says No Content.
    private sealed class FakeWebsite(Func<string, HttpStatusCode?> answer) : HttpMessageHandler
    {
        public static readonly byte[] Picture = [0x89, 0x50, 0x4E, 0x47];

        public List<string> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var url = request.RequestUri!.AbsoluteUri;
            lock (Requests)
                Requests.Add(url);
            if (answer(url) is not { } status)
                throw new HttpRequestException("No answer.");

            return Task.FromResult(new HttpResponseMessage(status) { Content = new ByteArrayContent(status == HttpStatusCode.NoContent ? [] : Picture) });
        }
    }
}
