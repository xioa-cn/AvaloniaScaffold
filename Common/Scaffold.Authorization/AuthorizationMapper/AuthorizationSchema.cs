
using Scaffold.Authorization.AuthorizationMapper.Mapper;
using SqlSugar;

namespace Scaffold.Authorization.AuthorizationMapper;

/// <summary>授权库的结构初始化入口，不创建默认用户，也不分配权限。</summary>
public static class AuthorizationSchema {
    /// <summary>在一个事务内执行生成的 Code First 建表调用；结构初始化失败就回滚，并让调用方收到原始错误。</summary>
    /// <remarks>InitializeTables 根据当前实体映射处理数据库结构，不是有版本号的数据迁移脚本。改列名等变更应先用旧库副本验证。</remarks>
    public static void EnsureSqliteSchema(this AuthorizationDbContext context) {
        var ado = context.Database.Ado;
        ado.BeginTran();
        try {
            // 生成器为每个匹配的实体生成 Database.CodeFirst.InitTables<实体>()，这里不需要维护第二份表清单。
            context.InitializeTables();
            ado.ExecuteCommand(Repositories.ButtonPermissionRepository.CreateTable);
            ado.ExecuteCommand("""
                CREATE TABLE IF NOT EXISTS AuthorizationSchemaComment (
                    TableName TEXT NOT NULL, ColumnName TEXT NOT NULL, Description TEXT NOT NULL,
                    PRIMARY KEY (TableName, ColumnName)
                )
                """);
            WriteComments(context.Database.EntityMaintenance.GetEntityInfo<AuthorizationGrade>());
            WriteComments(context.Database.EntityMaintenance.GetEntityInfo<AuthorizationUser>());
            ado.CommitTran();
        } catch {
            ado.RollbackTran();
            throw;
        }

        void WriteComments(EntityInfo entity) {
            Save("", entity.TableDescription);
            foreach (var column in entity.Columns.Where(column => !column.IsIgnore))
                Save(column.DbColumnName, column.ColumnDescription);

            void Save(string columnName, string? description) {
                if (string.IsNullOrEmpty(description)) return;
                ado.ExecuteCommand("""
                    INSERT INTO AuthorizationSchemaComment (TableName, ColumnName, Description) VALUES (@table, @column, @description)
                    ON CONFLICT(TableName, ColumnName) DO UPDATE SET Description = excluded.Description
                    WHERE Description <> excluded.Description
                    """, new SugarParameter("@table", entity.DbTableName), new SugarParameter("@column", columnName),
                    new SugarParameter("@description", description));
            }
        }
    }
}
