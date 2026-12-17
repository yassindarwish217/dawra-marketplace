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

    // Names from the database stay as written, isolated so an address like "18 Road 9" keeps its order on a right-to-left page.
    [Theory]
    [InlineData("<h3>Koshary Large</h3>", "<h3><bdi>Koshary Large</bdi></h3>")]
    [InlineData("<td>customer_demo</td>", "<td><bdi>customer_demo</bdi></td>")]
    [InlineData("<strong>18 Road 9, flat 4</strong>", "<strong><bdi>18 Road 9, flat 4</bdi></strong>")]
    [InlineData("<option>SAVE10</option>", "<option>SAVE10</option>")]
    [InlineData("<title>Cairo Grill</title>", "<title>Cairo Grill</title>")]
    public void NamesFromTheDatabaseAreLeftAlone(string html, string expected) =>
        Assert.Equal(expected, Localizer.Translate(html));

    [Theory]
    [InlineData("<p>17 Dec, 02:46</p>", "<p>17 ديسمبر، 02:46</p>")]
    [InlineData("<span>−EGP 15.00</span>", "<span>−15.00 ج.م</span>")]
    [InlineData("<a>← Back to cart</a>", "<a>→ العودة إلى السلة</a>")]
    [InlineData("<th>2 stars</th>", "<th>نجمتان</th>")]
    public void OrderPageTextIsTranslated(string english, string arabic) =>
        Assert.Equal(arabic, Localizer.Translate(english));

    [Fact]
    public void EveryMessageHasAnArabicVersion()
    {
        var missing = Messages.All.Where(m => Localizer.Lookup(m) is null).ToList();
        Assert.True(missing.Count == 0, "Missing Arabic: " + string.Join(" | ", missing));
    }
}
