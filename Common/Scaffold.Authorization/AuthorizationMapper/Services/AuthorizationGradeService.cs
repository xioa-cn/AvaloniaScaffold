using Scaffold.Authorization.AuthorizationMapper.Repositories;
using Scaffold.Common.Utils.Repository.Domain;
using Scaffold.Authorization.AuthorizationMapper.Mapper;

namespace Scaffold.Authorization.AuthorizationMapper.Services;

public interface IAuthorizationGradeService {
    Task<List<AuthorizationGrade>> ListGradesAsync();

    Task<AuthorizationGrade> CreateGradeAsync(int level, string name, string? description = null,
        CancellationToken cancellationToken = default);

    Task<bool> UpdateGradeAsync(int id, string name, string? description);
    Task<bool> DeleteUnusedGradeAsync(int id);
}

internal sealed class AuthorizationGradeService(
    IAuthorizationGradeRepository grades,
    IUnitOfWork<AuthorizationDbContext> unitOfWork) : IAuthorizationGradeService {
    public Task<List<AuthorizationGrade>> ListGradesAsync() {
        grades.EnsureSchemaReady();
        return grades.Query().OrderBy(grade => grade.Level).ToListAsync();
    }

    public async Task<AuthorizationGrade> CreateGradeAsync(int level, string name, string? description = null,
        CancellationToken cancellationToken = default) {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        grades.EnsureSchemaReady();
        var grade = new AuthorizationGrade { Level = level, Name = name, Description = description };
        grades.Add(grade);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return grade;
    }

    public async Task<bool> UpdateGradeAsync(int id, string name, string? description) {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        grades.EnsureSchemaReady();
        var grade = await grades.FindAsync([id]);
        if (grade is null) return false;
        grade.Name = name;
        grade.Description = description;
        grades.Update(grade);
        return await unitOfWork.SaveChangesAsync() > 0;
    }

    public Task<bool> DeleteUnusedGradeAsync(int id) {
        grades.EnsureSchemaReady();
        return grades.DeleteUnusedAsync(id);
    }
}