using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Drevenka.Infrastructure.Migrations;

public partial class StockAndAuditIntegrity : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // xmin je systémový sloupec PostgreSQL dostupný na každém řádku.
        migrationBuilder.AddCheckConstraint(
            name: "CK_StockItem_PhysicalQuantity_CoversReservations",
            table: "StockItems",
            sql: "\"PhysicalQuantity\" >= \"ReservedQuantity\"");

        migrationBuilder.Sql("""
            CREATE FUNCTION reject_stock_movement_change() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                RAISE EXCEPTION 'Skladový deník dovoluje pouze nové záznamy.' USING ERRCODE = 'check_violation';
            END;
            $$;
            CREATE TRIGGER stock_movements_append_only
                BEFORE UPDATE OR DELETE OR TRUNCATE ON "StockMovements"
                FOR EACH STATEMENT EXECUTE FUNCTION reject_stock_movement_change();

            CREATE FUNCTION reject_customer_deletion() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                RAISE EXCEPTION 'Evidence zákazníků se uchovává kvůli historii objednávek.' USING ERRCODE = 'check_violation';
            END;
            $$;
            CREATE TRIGGER customers_keep_history
                BEFORE DELETE OR TRUNCATE ON "Customers"
                FOR EACH STATEMENT EXECUTE FUNCTION reject_customer_deletion();
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DROP TRIGGER customers_keep_history ON "Customers";
            DROP FUNCTION reject_customer_deletion();
            DROP TRIGGER stock_movements_append_only ON "StockMovements";
            DROP FUNCTION reject_stock_movement_change();
            """);
        migrationBuilder.DropCheckConstraint("CK_StockItem_PhysicalQuantity_CoversReservations", "StockItems");
    }
}
