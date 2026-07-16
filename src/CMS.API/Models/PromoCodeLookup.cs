namespace CMS.API.Models;

/// <summary>
/// Slim Promotion2 row for the FeaturedPromoItem PromoCode autocomplete: the user types a
/// PromoCode, picks a suggestion, and the form stores <see cref="Pkid"/> as Promotion_pkid.
/// <see cref="Topic"/> / <see cref="Description"/> ride along so the form can pre-fill its own
/// (separate) columns from the promo when they are still blank.
/// </summary>
public class PromoCodeLookup
{
    public int Pkid { get; set; }
    public string PromoCode { get; set; } = "";
    public string Topic { get; set; } = "";
    public string Description { get; set; } = "";
}
