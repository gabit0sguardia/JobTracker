using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JobTracker.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddIdempotencyScope : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_IdempotencyRecords_UserId_IdempotencyKey_RequestPath",
                table: "IdempotencyRecords");

            migrationBuilder.AlterColumn<string>(
                name: "RequestBodyHash",
                table: "IdempotencyRecords",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(2000)",
                oldMaxLength: 2000);

            migrationBuilder.AddColumn<Guid>(
                name: "ScopeId",
                table: "IdempotencyRecords",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateIndex(
                name: "IX_IdempotencyRecords_UserId_ScopeId_IdempotencyKey_RequestPath",
                table: "IdempotencyRecords",
                columns: new[] { "UserId", "ScopeId", "IdempotencyKey", "RequestPath" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_IdempotencyRecords_UserId_ScopeId_IdempotencyKey_RequestPath",
                table: "IdempotencyRecords");

            migrationBuilder.DropColumn(
                name: "ScopeId",
                table: "IdempotencyRecords");

            migrationBuilder.AlterColumn<string>(
                name: "RequestBodyHash",
                table: "IdempotencyRecords",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(64)",
                oldMaxLength: 64);

            migrationBuilder.CreateIndex(
                name: "IX_IdempotencyRecords_UserId_IdempotencyKey_RequestPath",
                table: "IdempotencyRecords",
                columns: new[] { "UserId", "IdempotencyKey", "RequestPath" },
                unique: true);
        }
    }
}
