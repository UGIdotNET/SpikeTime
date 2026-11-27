using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SpikeTime.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261127184448_AddTaskVersion : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<long>(
            name: "Version",
            table: "Tasks",
            type: "INTEGER",
            nullable: false,
            defaultValue: 0L);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "Version",
            table: "Tasks");
    }
}
