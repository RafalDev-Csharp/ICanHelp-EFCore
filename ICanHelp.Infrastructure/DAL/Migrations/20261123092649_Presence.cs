using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ICanHelp.Infrastructure.DAL.Migrations
{
    /// <inheritdoc />
    public partial class Presence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ActiveUntil",
                table: "AnnouncementAlerts",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExpiresAt",
                table: "AnnouncementAlerts",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "UX_AnnouncementAlerts_UserId_Presence",
                table: "AnnouncementAlerts",
                column: "UserId",
                unique: true,
                filter: "[Kind] = N'Presence'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_AnnouncementAlerts_UserId_Presence",
                table: "AnnouncementAlerts");

            migrationBuilder.DropColumn(
                name: "ActiveUntil",
                table: "AnnouncementAlerts");

            migrationBuilder.DropColumn(
                name: "ExpiresAt",
                table: "AnnouncementAlerts");
        }
    }
}
