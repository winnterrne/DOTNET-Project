using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DFGymCenter.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SyncOoadAndPdfFeatures : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Equipment_Issues_Members_Reported_By",
                table: "Equipment_Issues");

            migrationBuilder.AddColumn<string>(
                name: "Avatar_Url",
                table: "Users",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Failure_Reason",
                table: "Payments",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Idempotency_Key",
                table: "Payments",
                type: "character varying(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "Reported_By",
                table: "Equipment_Issues",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<string>(
                name: "Rooms_Json",
                table: "Branches",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Payments_Idempotency_Key",
                table: "Payments",
                column: "Idempotency_Key",
                unique: true,
                filter: "\"Idempotency_Key\" IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_Equipment_Issues_Members_Reported_By",
                table: "Equipment_Issues",
                column: "Reported_By",
                principalTable: "Members",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Equipment_Issues_Members_Reported_By",
                table: "Equipment_Issues");

            migrationBuilder.DropIndex(
                name: "IX_Payments_Idempotency_Key",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "Avatar_Url",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "Failure_Reason",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "Idempotency_Key",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "Rooms_Json",
                table: "Branches");

            migrationBuilder.AlterColumn<Guid>(
                name: "Reported_By",
                table: "Equipment_Issues",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Equipment_Issues_Members_Reported_By",
                table: "Equipment_Issues",
                column: "Reported_By",
                principalTable: "Members",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
