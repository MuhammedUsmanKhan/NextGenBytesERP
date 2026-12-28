using NextGenBytes.ERP.Application.Common;
using NextGenBytes.ERP.Application.Production.DTOs;

namespace NextGenBytes.ERP.Application.Production.Interfaces;

public interface IItemRecipeService
{
    Task<ApiResponse<PagedResponse<ItemRecipeListDto>>> GetAllAsync(
        int page, int pageSize, string? search, Guid? productTypeId, string? status);

    Task<ApiResponse<ItemRecipeResponse>> GetByIdAsync(Guid id);

    Task<ApiResponse<string>> GetNextRecipeCodeAsync();

    Task<ApiResponse<List<ItemRecipeProductOptionDto>>> GetEligibleProductsAsync(string? search);

    Task<ApiResponse<List<ItemRecipeProductOptionDto>>> GetEligibleIngredientItemsAsync(
        Guid parentProductId, string? search);

    Task<ApiResponse<ItemRecipeResponse>> CreateAsync(CreateItemRecipeRequest request, string createdBy);

    Task<ApiResponse<ItemRecipeResponse>> UpdateAsync(Guid id, UpdateItemRecipeRequest request, string updatedBy);

    Task<ApiResponse<bool>> DeleteAsync(Guid id, string deletedBy);
}
