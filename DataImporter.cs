using System;
using System.Collections.Generic;
using System.Data;
using Microsoft.Data.SqlClient;
using ClosedXML.Excel;
using System.Linq;

public class DataImporter
{
    private string connectionString = @"Server=localhost\SQLEXPRESS;Database=ShoeStoreDB;Trusted_Connection=True;TrustServerCertificate=True;";

    // ВАЖНО: Этот метод оставляем, он ищет ID или создает новую запись в справочниках
    private int GetIdOrInsert(string tableName, string columnName, string value, SqlConnection conn, SqlTransaction trans)
    {
        if (string.IsNullOrWhiteSpace(value)) return 1;

        string selectSql = $"SELECT {tableName}ID FROM [{tableName}] WHERE {columnName} = @val";
        using (var cmd = new SqlCommand(selectSql, conn, trans))
        {
            cmd.Parameters.AddWithValue("@val", value.Trim());
            var result = cmd.ExecuteScalar();
            if (result != null) return (int)result;
        }

        string insertSql = $"INSERT INTO [{tableName}] ({columnName}) OUTPUT INSERTED.{tableName}ID VALUES (@val)";
        using (var cmd = new SqlCommand(insertSql, conn, trans))
        {
            cmd.Parameters.AddWithValue("@val", value.Trim());
            return (int)cmd.ExecuteScalar();
        }
    }

    // 1. Импорт пунктов выдачи (запускать первым)
    public void ImportPickupPoints(string filePath)
    {
        using (var workbook = new XLWorkbook(filePath))
        {
            var worksheet = workbook.Worksheet(1);
            var rows = worksheet.RangeUsed().RowsUsed(); // Без заголовка по скрину

            using (SqlConnection conn = new SqlConnection(connectionString))
            {
                conn.Open();
                foreach (var row in rows)
                {
                    string sql = "INSERT INTO PickupPoint (PickupPointAddress) VALUES (@addr)";
                    using (var cmd = new SqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@addr", row.Cell(1).GetValue<string>());
                        cmd.ExecuteNonQuery();
                    }
                }
            }
        }
    }

    // 2. Импорт пользователей
    public void ImportUsers(string filePath)
    {
        using (var workbook = new XLWorkbook(filePath))
        {
            var worksheet = workbook.Worksheet(1);
            var rows = worksheet.RangeUsed().RowsUsed().Skip(1);

            using (SqlConnection conn = new SqlConnection(connectionString))
            {
                conn.Open();
                foreach (var row in rows)
                {
                    int roleId = GetIdOrInsert("Role", "RoleName", row.Cell(1).GetValue<string>(), conn, null);
                    
                    string fullFio = row.Cell(2).GetValue<string>();
                    string[] fioParts = fullFio.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    
                    string sql = @"INSERT INTO [User] (UserSurname, UserName, UserPatronymic, UserLogin, UserPassword, UserRole) 
                                   VALUES (@s, @n, @p, @l, @pass, @r)";
                    using (var cmd = new SqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@s", fioParts.Length > 0 ? fioParts[0] : "");
                        cmd.Parameters.AddWithValue("@n", fioParts.Length > 1 ? fioParts[1] : "");
                        cmd.Parameters.AddWithValue("@p", fioParts.Length > 2 ? fioParts[2] : "");
                        cmd.Parameters.AddWithValue("@l", row.Cell(3).GetValue<string>());
                        cmd.Parameters.AddWithValue("@pass", row.Cell(4).GetValue<string>());
                        cmd.Parameters.AddWithValue("@r", roleId);
                        cmd.ExecuteNonQuery();
                    }
                }
            }
        }
    }

    // 3. Импорт товаров
    public void ImportProducts(string filePath)
    {
        using (var workbook = new XLWorkbook(filePath))
        {
            var worksheet = workbook.Worksheet(1);
            var rows = worksheet.RangeUsed().RowsUsed().Skip(1);

            using (SqlConnection conn = new SqlConnection(connectionString))
            {
                conn.Open();
                foreach (var row in rows)
                {
                    int catId = GetIdOrInsert("Category", "CategoryName", row.Cell(7).GetValue<string>(), conn, null);
                    int manId = GetIdOrInsert("Manufacturer", "ManufacturerName", row.Cell(6).GetValue<string>(), conn, null);
                    int supId = GetIdOrInsert("Supplier", "SupplierName", row.Cell(5).GetValue<string>(), conn, null);

                    string sql = @"INSERT INTO Product (ProductArticleNumber, ProductName, ProductUnit, ProductCost, 
                                   ProductMaximumDiscount, ProductManufacturerID, ProductSupplierID, ProductCategoryID, 
                                   ProductCurrentDiscount, ProductQuantityInStock, ProductDescription, ProductPhoto)
                                   VALUES (@art, @name, @unit, @cost, 15, @manId, @supId, @catId, @currDisc, @qty, @desc, @photo)";

                    using (SqlCommand cmd = new SqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@art", row.Cell(1).GetValue<string>());
                        cmd.Parameters.AddWithValue("@name", row.Cell(2).GetValue<string>());
                        cmd.Parameters.AddWithValue("@unit", row.Cell(3).GetValue<string>());
                        cmd.Parameters.AddWithValue("@cost", row.Cell(4).GetValue<decimal>());
                        cmd.Parameters.AddWithValue("@manId", manId);
                        cmd.Parameters.AddWithValue("@supId", supId);
                        cmd.Parameters.AddWithValue("@catId", catId);
                        cmd.Parameters.AddWithValue("@currDisc", row.Cell(8).GetValue<int>());
                        cmd.Parameters.AddWithValue("@qty", row.Cell(9).GetValue<int>());
                        cmd.Parameters.AddWithValue("@desc", row.Cell(10).GetValue<string>());
                        cmd.Parameters.AddWithValue("@photo", row.Cell(11).GetValue<string>());
                        cmd.ExecuteNonQuery();
                    }
                }
            }
        }
    }

    // 4. Импорт заказов
    public void ImportOrders(string filePath)
    {
        using (var workbook = new XLWorkbook(filePath))
        {
            var worksheet = workbook.Worksheet(1);
            var rows = worksheet.RangeUsed().RowsUsed().Skip(1);
    
            using (SqlConnection conn = new SqlConnection(connectionString))
            {
                conn.Open();
                foreach (var row in rows)
                {
                    try
                    {
                        string sqlOrder = @"INSERT INTO [Order] (OrderStatus, OrderDate, OrderDeliveryDate, OrderPickupPointID, OrderClientFullName, OrderCode)
                                            OUTPUT INSERTED.OrderID
                                            VALUES (@status, @date, @deliv, @point, @client, @code)";
    
                        int orderId;
                        using (var cmd = new SqlCommand(sqlOrder, conn))
                        {
                            cmd.Parameters.AddWithValue("@status", row.Cell(8).GetValue<string>());
                            
                            // Безопасное чтение даты заказа (колонки C и D)
                            DateTime orderDate;
                            if (!DateTime.TryParse(row.Cell(3).GetValue<string>(), out orderDate))
                                orderDate = DateTime.Now; // Если дата "битая" (30.02), ставим текущую
    
                            DateTime deliveryDate;
                            if (!DateTime.TryParse(row.Cell(4).GetValue<string>(), out deliveryDate))
                                deliveryDate = DateTime.Now.AddDays(3);
    
                            cmd.Parameters.AddWithValue("@date", orderDate);
                            cmd.Parameters.AddWithValue("@deliv", deliveryDate);
                            cmd.Parameters.AddWithValue("@point", row.Cell(5).GetValue<int>());
                            cmd.Parameters.AddWithValue("@client", row.Cell(6).GetValue<string>());
                            cmd.Parameters.AddWithValue("@code", row.Cell(7).GetValue<int>());
                            orderId = (int)cmd.ExecuteScalar();
                        }
    
                        // Разбор артикулов
                        string productData = row.Cell(2).GetValue<string>();
                        string[] parts = productData.Split(',');
                        for (int i = 0; i < parts.Length; i += 2)
                        {
                            string sqlItem = "INSERT INTO OrderProduct (OrderID, ProductArticleNumber, ProductCount) VALUES (@oid, @art, @count)";
                            using (var cmd = new SqlCommand(sqlItem, conn))
                            {
                                cmd.Parameters.AddWithValue("@oid", orderId);
                                cmd.Parameters.AddWithValue("@art", parts[i].Trim());
                                cmd.Parameters.AddWithValue("@count", int.Parse(parts[i + 1].Trim()));
                                cmd.ExecuteNonQuery();
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        // Если одна строка заказа битая, выводим ошибку в консоль и идем дальше
                        Console.WriteLine($"Ошибка в строке {row.RowNumber()}: {ex.Message}");
                    }
                }
            }
        }
    }
}