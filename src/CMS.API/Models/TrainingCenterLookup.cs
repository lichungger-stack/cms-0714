namespace CMS.API.Models;

/// <summary>
/// Slim lookup row for TrainingCenter, used to build the FeaturedPromoItem board's tabs
/// (tab label = <see cref="Name"/>, tab value = <see cref="Pkid"/>).
/// </summary>
public class TrainingCenterLookup
{
    public short Pkid { get; set; }
    public string Name { get; set; } = "";
}
