using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DFGymCenter.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class FixAuditMissingFeatures : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Certifications",
                table: "Trainers",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Is_Active",
                table: "Membership_Plans",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "Created_At",
                table: "Member_Cards",
                type: "timestamp without time zone",
                nullable: false,
                defaultValueSql: "NOW()");

            migrationBuilder.AddColumn<DateTime>(
                name: "Handled_At",
                table: "Freeze_Requests",
                type: "timestamp without time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Note",
                table: "Freeze_Requests",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "Staff_Id",
                table: "Equipment_Issues_Logs",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<string>(
                name: "By_Name",
                table: "Equipment_Issues_Logs",
                type: "character varying(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Code",
                table: "Equipment",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "Created_At",
                table: "Equipment",
                type: "timestamp without time zone",
                nullable: false,
                defaultValueSql: "NOW()");

            migrationBuilder.AddColumn<bool>(
                name: "Is_Active",
                table: "Classes",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "Note",
                table: "Bookings",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Certifications",
                table: "Trainers");

            migrationBuilder.DropColumn(
                name: "Is_Active",
                table: "Membership_Plans");

            migrationBuilder.DropColumn(
                name: "Created_At",
                table: "Member_Cards");

            migrationBuilder.DropColumn(
                name: "Handled_At",
                table: "Freeze_Requests");

            migrationBuilder.DropColumn(
                name: "Note",
                table: "Freeze_Requests");

            migrationBuilder.DropColumn(
                name: "By_Name",
                table: "Equipment_Issues_Logs");

            migrationBuilder.DropColumn(
                name: "Code",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "Created_At",
                table: "Equipment");

            migrationBuilder.DropColumn(
                name: "Is_Active",
                table: "Classes");

            migrationBuilder.DropColumn(
                name: "Note",
                table: "Bookings");

            migrationBuilder.AlterColumn<Guid>(
                name: "Staff_Id",
                table: "Equipment_Issues_Logs",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }
    }
}
