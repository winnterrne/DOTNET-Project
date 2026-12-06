using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DFGymCenter.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class FixAuditIssuesAndIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Checkins_Member_Id",
                table: "Checkins");

            migrationBuilder.AddColumn<bool>(
                name: "Is_Deleted",
                table: "Trainer_Availabilities",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Payment_Url",
                table: "Payments",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Checkins_Member_Id",
                table: "Checkins",
                column: "Member_Id",
                unique: true,
                filter: "\"Check_Out_At\" IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Checkins_Member_Id",
                table: "Checkins");

            migrationBuilder.DropColumn(
                name: "Is_Deleted",
                table: "Trainer_Availabilities");

            migrationBuilder.DropColumn(
                name: "Payment_Url",
                table: "Payments");

            migrationBuilder.CreateIndex(
                name: "IX_Checkins_Member_Id",
                table: "Checkins",
                column: "Member_Id");
        }
    }
}
