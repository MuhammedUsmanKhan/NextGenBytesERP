using NextGenBytes.ERP.Application.Common;
using NextGenBytes.ERP.Application.Production.DTOs;

namespace NextGenBytes.ERP.Application.Production.Interfaces;

public interface IMaterialRequirementService
{
    Task<ApiResponse<PagedResponse<MaterialRequirementListDto>>> GetAllAsync(
        int page, int pageSize, string? search, string? status);

    Task<ApiResponse<MaterialRequirementResponse>> GetByIdAsync(Guid id);

    Task<ApiResponse<string>> GetNextCodeAsync();

    Task<ApiResponse<CalculateMaterialRequirementResponse>> CalculateAsync(
        CalculateMaterialRequirementRequest request);

    Task<ApiResponse<MaterialRequirementResponse>> CreateDraftAsync(
        SaveMaterialRequirementRequest request, string createdBy);

    Task<ApiResponse<MaterialRequirementResponse>> UpdateDraftAsync(
        Guid id, SaveMaterialRequirementRequest request, string updatedBy);

    Task<ApiResponse<ConfirmMaterialRequirementResponse>> ConfirmAsync(
        Guid id, string confirmedBy);

    Task<ApiResponse<MaterialRequirementResponse>> CancelAsync(
        Guid id, string cancelledBy);

    Task<ApiResponse<bool>> DeleteDraftAsync(Guid id, string deletedBy);
}
