using Marketplace;
using Xunit;

namespace Dawra.Tests;

public class LocalizationTests
{
    [Theory]
    [InlineData("<h1>My cart</h1>", "<h1>سلتي</h1>")]
    [InlineData("<span>EGP 45.00</span>", "<span>45.00 ج.م</span>")]
    [InlineData("<p>Est. 25 min</p>", "<p>حوالي 25 دقيقة</p>")]
    [InlineData("<p>Maadi · Open now</p>", "<p>المعادي · مفتوح الآن</p>")]
    [InlineData("<button aria-label='One more Koshary'>+</button>", "<button aria-label='زوّد Koshary'>+</button>")]
    [InlineData("<td>16 Dec 2028</td>", "<td>16 ديسمبر 2028</td>")]
    [InlineData("<small>Dec 16, 22:18</small>", "<small>16 ديسمبر، 22:18</small>")]
    public void InterfaceTextIsTranslated(string english, string arabic) =>
        Assert.Equal(arabic, Localizer.Translate(english));

    [Theory]
    [InlineData("<h3>Koshary Large</h3>")]
    [InlineData("<td>customer_demo</td>")]
    public void NamesFromTheDatabaseAreLeftAlone(string html) =>
        Assert.Equal(html, Localizer.Translate(html));

    [Fact]
    public void EveryMessageHasAnArabicVersion()
    {
        var missing = Messages.All.Where(m => Localizer.Lookup(m) is null).ToList();
        Assert.True(missing.Count == 0, "Missing Arabic: " + string.Join(" | ", missing));
    }
}
