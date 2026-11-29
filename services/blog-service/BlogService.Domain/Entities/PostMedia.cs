// File: BlogService.Domain/Entities/PostMedia.cs
// layer:    Domain / Entities
// purpose:  Join table linking posts to media assets (S36) — inline images,
//           galleries, attachments. Cover uses Post.CoverAssetId instead.

namespace BlogService.Domain.Entities;

public sealed class PostMedia
{
    public Guid Id { get; set; }
    public Guid PostId { get; set; }
    public Post? Post { get; set; }
    public Guid MediaAssetId { get; set; }
    public MediaAsset? MediaAsset { get; set; }
    public string Role { get; set; } = "inline"; // inline | gallery | attachment
    public int Position { get; set; }
    public string? AltText { get; set; }
    public DateTime CreatedAt { get; set; }
}
