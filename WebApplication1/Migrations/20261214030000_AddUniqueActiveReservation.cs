using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using WebApplication1.Data;

#nullable disable

namespace WebApplication1.Migrations
{
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20261214030000_AddUniqueActiveReservation")]
    public partial class AddUniqueActiveReservation : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Reservations_ClientId_BookId",
                table: "Reservations",
                columns: new[] { "ClientId", "BookId" },
                unique: true,
                filter: "\"Status\" IN (0, 1)");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Reservations_ClientId_BookId",
                table: "Reservations");
        }
    }
}
