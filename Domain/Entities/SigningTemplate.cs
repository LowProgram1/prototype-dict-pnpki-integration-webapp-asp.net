namespace DigiSign.Domain.Entities;

public class SigningTemplate
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string AnchorText { get; set; } = "[[SIGN_HERE]]";
    public float SignatureWidth { get; set; } = 200f;
    public float SignatureHeight { get; set; } = 80f;
    public int SignerId { get; set; }
    public Signer Signer { get; set; } = null!;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public bool IsActive { get; set; } = true;
}
