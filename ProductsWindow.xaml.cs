using System;
using System.Collections.Generic;
using Microsoft.Data.SqlClient;
using System.Windows;
using System.Linq;
using System.Windows.Controls;

namespace ShoeStore
{
    public partial class ProductsWindow : Window
    {
        private string connStr = @"Server=localhost\SQLEXPRESS;Database=ShoeStoreDB;Trusted_Connection=True;TrustServerCertificate=True;";
        private List<Product> allProducts = new List<Product>();

        public ProductsWindow(string userFio, string role)
        {
            InitializeComponent();
            if (role == "Администратор") ButtonAddProduct.Visibility = Visibility.Visible;
            TextBlockUserFIO.Text = $"{userFio} ({role})";
            LoadData();
        }

        private void LoadData()
        {
            LoadManufacturers();
            LoadProducts();
            ComboSort.SelectedIndex = 0;
            ApplyFilters();
        }

        private void LoadManufacturers()
        {
            ComboFilter.Items.Add("Все производители");
            try
            {
                using (SqlConnection conn = new SqlConnection(connStr))
                {
                    conn.Open();
                    var cmd = new SqlCommand("SELECT ManufacturerName FROM Manufacturer", conn);
                    var r = cmd.ExecuteReader();
                    while (r.Read()) ComboFilter.Items.Add(r[0].ToString());
                }
                ComboFilter.SelectedIndex = 0;
            }
            catch { }
        }

        private void LoadProducts()
        {
            allProducts.Clear();
            try
            {
                using (SqlConnection conn = new SqlConnection(connStr))
                {
                    conn.Open();
                    string sql = @"SELECT ProductArticleNumber, ProductName, ProductDescription, ProductCost, 
                                   ProductCurrentDiscount, ProductQuantityInStock, ProductPhoto,
                                   ManufacturerName, CategoryName
                                   FROM Product
                                   JOIN Manufacturer ON Product.ProductManufacturerID = Manufacturer.ManufacturerID
                                   JOIN Category ON Product.ProductCategoryID = Category.CategoryID";

                    using (SqlCommand cmd = new SqlCommand(sql, conn))
                    using (SqlDataReader r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            string photo = r["ProductPhoto"].ToString();
                            string photoPath = string.IsNullOrEmpty(photo) ? "picture.png" : photo;

                            allProducts.Add(new Product {
                                Article = r["ProductArticleNumber"].ToString(),
                                Name = r["ProductName"].ToString(),
                                Description = r["ProductDescription"].ToString(),
                                Cost = (decimal)r["ProductCost"],
                                Discount = Convert.ToInt32(r["ProductCurrentDiscount"]),
                                Quantity = Convert.ToInt32(r["ProductQuantityInStock"]),
                                Manufacturer = r["ManufacturerName"].ToString(),
                                Category = r["CategoryName"].ToString(),
                                PhotoPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, photoPath)
                            });
                        }
                    }
                }
                ApplyFilters();
            }
            catch (Exception ex) { MessageBox.Show(ex.Message); }
        }

        // Этот метод вызывается при любом изменении фильтров
        private void FilterChanged(object sender, EventArgs e)
        {
            ApplyFilters();
        }

        private void ApplyFilters()
        {
            var filtered = allProducts.AsEnumerable();

            // 1. Поиск (по названию и описанию)
            string search = TextBoxSearch.Text.ToLower();
            if (!string.IsNullOrWhiteSpace(search))
            {
                filtered = filtered.Where(p => p.Name.ToLower().Contains(search) || 
                                              p.Description.ToLower().Contains(search));
            }

            // 2. Фильтрация по производителю
            if (ComboFilter.SelectedIndex > 0)
            {
                string man = ComboFilter.SelectedItem.ToString();
                filtered = filtered.Where(p => p.Manufacturer == man);
            }

            // 3. Сортировка по количеству
            if (ComboSort.SelectedIndex == 1) // Возрастание
                filtered = filtered.OrderBy(p => p.Quantity);
            else if (ComboSort.SelectedIndex == 2) // Убывание
                filtered = filtered.OrderByDescending(p => p.Quantity);

            var result = filtered.ToList();
            ListBoxProducts.ItemsSource = result;
            
            // Вывод кол-ва строк (тоже требование задания)
            TextBlockCount.Text = $"Найдено: {result.Count} из {allProducts.Count}";
        }

        private void Exit_Click(object sender, RoutedEventArgs e)
        {
            new MainWindow().Show();
            this.Close();
        }

        private void DeleteProduct_Click(object sender, RoutedEventArgs e)
        {
            var product = (sender as Button).DataContext as Product;
            if (product == null || string.IsNullOrEmpty(product.Article)) 
            {
                MessageBox.Show("Не удалось определить артикул товара для удаления.");
                return;
            }

            if (MessageBox.Show($"Удалить товар {product.Name}?", "Подтверждение", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
            {
                try
                {
                    using (SqlConnection conn = new SqlConnection(connStr))
                    {
                        conn.Open();

                        // 1. Проверка на наличие в заказах
                        var cmdCheck = new SqlCommand("SELECT COUNT(*) FROM OrderProduct WHERE ProductArticleNumber = @art", conn);
                        cmdCheck.Parameters.AddWithValue("@art", product.Article);

                        if ((int)cmdCheck.ExecuteScalar() > 0)
                        {
                            MessageBox.Show("Этот товар нельзя удалить, так как он уже заказан кем-то!");
                            return;
                        }

                        // 2. Само удаление
                        var cmdDel = new SqlCommand("DELETE FROM Product WHERE ProductArticleNumber = @art", conn);
                        cmdDel.Parameters.AddWithValue("@art", product.Article);
                        cmdDel.ExecuteNonQuery();
                    }
                    LoadProducts();
                }
                catch (Exception ex) { MessageBox.Show("Ошибка при удалении: " + ex.Message); }
            }
        }

        // Открытие окна добавления/редактирования
        private void AddProduct_Click(object sender, RoutedEventArgs e)
        {
            OpenAddEditWindow(null);
        }

        private void EditProduct_Click(object sender, RoutedEventArgs e)
        {
            var product = (sender as Button).DataContext as Product;
            OpenAddEditWindow(product);
        }

        private void OpenAddEditWindow(Product product)
        {
            AddEditProductWindow win = new AddEditProductWindow(product);
            if (win.ShowDialog() == true) // Если нажали "Сохранить" (DialogResult = true)
            {
                LoadProducts(); // Перечитываем из базы
                ApplyFilters(); // Применяем текущие фильтры
            }
        }

        
    }
}