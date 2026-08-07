using System.ComponentModel.DataAnnotations;
using PanMemory.Domain.Enums;

namespace PanMemory.Api.Dtos;

public class FundDto
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public FundType Type { get; set; }
    public decimal LatestNav { get; set; }
    public DateTime? LatestNavDate { get; set; }
    public decimal? LatestEstimation { get; set; }
    public DateTime? LatestEstimationTime { get; set; }
    public decimal? LatestChangePct { get; set; }
    public decimal? LatestNavChangePct { get; set; }
    public decimal? PreviousChangePct { get; set; }
}

public class CreateFundDto
{
    [Required, StringLength(10)]
    public string Code { get; set; } = string.Empty;

    [Required, StringLength(200)]
    public string Name { get; set; } = string.Empty;

    public FundType Type { get; set; }
}
