using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace InventoryReservation.Web.Migrations
{
    /// <inheritdoc />
    public partial class CreateInventory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "inventory");

            migrationBuilder.CreateTable(
                name: "Items",
                schema: "inventory",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Sku = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    ShelfLocation = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    ReorderPoint = table.Column<int>(type: "integer", nullable: true),
                    OnHand = table.Column<int>(type: "integer", nullable: false),
                    StockRevision = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Items", x => x.Id);
                    table.CheckConstraint("CK_Items_OnHand", " \"OnHand\" >= 0 ");
                    table.CheckConstraint("CK_Items_ReorderPoint", " \"ReorderPoint\" >= 0 ");
                    table.CheckConstraint("CK_Items_StockRevision", " \"StockRevision\" >= 0 ");
                });

            migrationBuilder.CreateTable(
                name: "Reservations",
                schema: "inventory",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ItemId = table.Column<int>(type: "integer", nullable: false),
                    RequesterName = table.Column<string>(type: "text", nullable: false),
                    Quantity = table.Column<int>(type: "integer", nullable: false),
                    DeadlineUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Status = table.Column<string>(type: "text", nullable: false),
                    CreatedByStaffId = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ClosedByStaffId = table.Column<string>(type: "text", nullable: true),
                    ClosedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Reservations", x => x.Id);
                    table.UniqueConstraint("AK_Reservations_Id_ItemId", x => new { x.Id, x.ItemId });
                    table.CheckConstraint("CK_Reservations_Closure", "(\"Status\" = 'Open' AND \"ClosedAtUtc\" IS NULL AND \"ClosedByStaffId\" IS NULL)\nOR (\"Status\" <> 'Open' AND \"ClosedAtUtc\" IS NOT NULL AND \"ClosedByStaffId\" IS NOT NULL)");
                    table.CheckConstraint("CK_Reservations_Quantity", " \"Quantity\" > 0 ");
                    table.CheckConstraint("CK_Reservations_Status", " \"Status\" IN ('Open', 'PickedUp', 'Cancelled', 'Released') ");
                    table.ForeignKey(
                        name: "FK_Reservations_AspNetUsers_ClosedByStaffId",
                        column: x => x.ClosedByStaffId,
                        principalSchema: "identity",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Reservations_AspNetUsers_CreatedByStaffId",
                        column: x => x.CreatedByStaffId,
                        principalSchema: "identity",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Reservations_Items_ItemId",
                        column: x => x.ItemId,
                        principalSchema: "inventory",
                        principalTable: "Items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SuccessfulOperations",
                schema: "inventory",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ItemId = table.Column<int>(type: "integer", nullable: false),
                    StaffId = table.Column<string>(type: "text", nullable: false),
                    Action = table.Column<string>(type: "text", nullable: false),
                    SavedInput = table.Column<string>(type: "jsonb", nullable: false),
                    SavedOutcome = table.Column<string>(type: "jsonb", nullable: false),
                    SavedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SuccessfulOperations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SuccessfulOperations_AspNetUsers_StaffId",
                        column: x => x.StaffId,
                        principalSchema: "identity",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SuccessfulOperations_Items_ItemId",
                        column: x => x.ItemId,
                        principalSchema: "inventory",
                        principalTable: "Items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StockMovements",
                schema: "inventory",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ItemId = table.Column<int>(type: "integer", nullable: false),
                    Action = table.Column<string>(type: "text", nullable: false),
                    QuantityChange = table.Column<int>(type: "integer", nullable: false),
                    StaffId = table.Column<string>(type: "text", nullable: false),
                    RecordedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Reason = table.Column<string>(type: "text", nullable: true),
                    ReservationId = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockMovements", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StockMovements_AspNetUsers_StaffId",
                        column: x => x.StaffId,
                        principalSchema: "identity",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StockMovements_Items_ItemId",
                        column: x => x.ItemId,
                        principalSchema: "inventory",
                        principalTable: "Items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StockMovements_Reservations_ReservationId_ItemId",
                        columns: x => new { x.ReservationId, x.ItemId },
                        principalSchema: "inventory",
                        principalTable: "Reservations",
                        principalColumns: new[] { "Id", "ItemId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Items_Sku",
                schema: "inventory",
                table: "Items",
                column: "Sku",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Reservations_ClosedByStaffId",
                schema: "inventory",
                table: "Reservations",
                column: "ClosedByStaffId");

            migrationBuilder.CreateIndex(
                name: "IX_Reservations_CreatedByStaffId",
                schema: "inventory",
                table: "Reservations",
                column: "CreatedByStaffId");

            migrationBuilder.CreateIndex(
                name: "IX_Reservations_ItemId_Status",
                schema: "inventory",
                table: "Reservations",
                columns: new[] { "ItemId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_ItemId",
                schema: "inventory",
                table: "StockMovements",
                column: "ItemId",
                unique: true,
                filter: " \"Action\" = 'OpeningCount' ");

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_ItemId_RecordedAtUtc",
                schema: "inventory",
                table: "StockMovements",
                columns: new[] { "ItemId", "RecordedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_ReservationId_ItemId",
                schema: "inventory",
                table: "StockMovements",
                columns: new[] { "ReservationId", "ItemId" });

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_StaffId",
                schema: "inventory",
                table: "StockMovements",
                column: "StaffId");

            migrationBuilder.CreateIndex(
                name: "IX_SuccessfulOperations_ItemId",
                schema: "inventory",
                table: "SuccessfulOperations",
                column: "ItemId");

            migrationBuilder.CreateIndex(
                name: "IX_SuccessfulOperations_StaffId",
                schema: "inventory",
                table: "SuccessfulOperations",
                column: "StaffId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StockMovements",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "SuccessfulOperations",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "Reservations",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "Items",
                schema: "inventory");
        }
    }
}
