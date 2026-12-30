using SigxorTranslate.Services;

namespace SigxorTranslate.Tests;

/// <summary>翻译站目录与图标排字段。</summary>
public sealed class WebTranslateCatalogTests
{
    [Fact]
    public void CatalogHasUniqueHttpsSitesInBothGroups()
    {
        Assert.Equal(7, WebTranslateCatalog.All.Count);
        Assert.Equal(
            WebTranslateCatalog.All.Count,
            WebTranslateCatalog.All.Select(site => site.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count());

        Assert.All(WebTranslateCatalog.All, site =>
        {
            Assert.Equal(Uri.UriSchemeHttps, site.HomeUrl.Scheme);
            Assert.False(string.IsNullOrWhiteSpace(site.Name));
            Assert.False(string.IsNullOrWhiteSpace(site.Group));
            Assert.False(string.IsNullOrWhiteSpace(site.Badge));
            Assert.True(site.Badge.Length <= 4);
            Assert.False(string.IsNullOrWhiteSpace(site.Color));
        });

        Assert.Contains(WebTranslateCatalog.All, site => site.Group == WebTranslateCatalog.DomesticGroup);
        Assert.Contains(WebTranslateCatalog.All, site => site.Group == WebTranslateCatalog.InternationalGroup);
        Assert.Equal(
            [WebTranslateCatalog.DomesticGroup, WebTranslateCatalog.InternationalGroup],
            WebTranslateCatalog.Groups);
    }

    [Fact]
    public void FindByIdIsCaseInsensitiveAndFallsBackToFirstSite()
    {
        Assert.Equal("deepl", WebTranslateCatalog.FindById("DeepL")?.Id);
        Assert.Null(WebTranslateCatalog.FindById("unknown"));
        Assert.Null(WebTranslateCatalog.FindById(null));
        Assert.Equal("youdao", WebTranslateCatalog.All[0].Id);
    }

    [Fact]
    public void ResolveUrlBuildsQueryOnlyForSitesThatSupportIt()
    {
        WebTranslateSite google = WebTranslateCatalog.FindById("google")!;
        Assert.Contains("text=hello%20world", google.ResolveUrl("hello world").AbsoluteUri);
        Assert.Equal(google.HomeUrl, google.ResolveUrl("  "));

        WebTranslateSite youdao = WebTranslateCatalog.FindById("youdao")!;
        Assert.Equal(youdao.HomeUrl, youdao.ResolveUrl("hello"));
    }
}
