namespace NextGenBytes.ERP.Application.Common.Options;

public sealed class CompanyOptions
{
    public const string SectionName = "Company";

    public string? Name { get; set; }
    public string? Address { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? NTN { get; set; }
    public string? STRN { get; set; }
    public string? LogoUrl { get; set; }
}
