// File: ProjectService.API/DTOs/CategoryUpsertRequestDto.cs
// Purpose: Admin create/update payload for a project category.

using ProjectService.Application.Interfaces;

namespace ProjectService.API.DTOs;

public sealed class CategoryUpsertRequestDto
{
    public string Name { get; set; } = string.Empty;
    public string IconKey { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;

    public CategoryUpsertRequest ToRequest() => new(Name, IconKey, SortOrder, IsActive);
}
