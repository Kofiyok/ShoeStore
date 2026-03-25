using System;
using System.Collections.Generic;
using Microsoft.Data.SqlClient;
using System.Windows;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using System.IO;

namespace ShoeStore
{
    public partial class AddEditProductWindow : Window
    {
        private string connStr = @"Server=localhost\SQLEXPRESS;Database=ShoeStoreDB;Trusted_Connection=True;TrustServerCertificate=True;";
        private Product currentProduct;
        private string selectedPhotoPath = "";

        public AddEditProductWindow(Product product)
        {
            InitializeComponent();
            currentProduct = product;
            LoadComboBoxes();

            if (currentProduct != null) // Редактирование
            {
                TbArticle.Text = currentProduct.Article;
                TbArticle.IsReadOnly = true;
                TbName.Text = currentProduct.Name;
                TbCost.Text = currentProduct.Cost.ToString();
                TbDiscount.Text = currentProduct.Discount.ToString();
                TbQuantity.Text = currentProduct.Quantity.ToString();
                TbDesc.Text = currentProduct.Description;
                CbCategory.SelectedItem = currentProduct.Category;
                CbManufacturer.SelectedItem = currentProduct.Manufacturer;
            }
            else // Если мы ДОБАВЛЯЕМ
            {
                TbArticle.IsReadOnly = false; // Для нового товара артикул нужно ввести
            }
        }

        private void LoadComboBoxes()
        {
            try
            {
                using (SqlConnection conn = new SqlConnection(connStr))
                {
                    conn.Open();
                    // Загружаем категории
                    var cmdCat = new SqlCommand("SELECT CategoryName FROM Category", conn);
                    using (var r = cmdCat.ExecuteReader()) 
                        while (r.Read()) CbCategory.Items.Add(r[0].ToString());

                    // Загружаем производителей
                    var cmdMan = new SqlCommand("SELECT ManufacturerName FROM Manufacturer", conn);
                    using (var r = cmdMan.ExecuteReader()) 
                        while (r.Read()) CbManufacturer.Items.Add(r[0].ToString());
                }
            }
            catch (Exception ex) { MessageBox.Show("Ошибка загрузки списков: " + ex.Message); }
        }

        private void SelectPhoto_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog ofd = new OpenFileDialog { Filter = "Images|*.jpg;*.png;*.jpeg" };
            if (ofd.ShowDialog() == true)
            {
                BitmapImage img = new BitmapImage(new Uri(ofd.FileName));
                if (img.PixelWidth > 300 || img.PixelHeight > 200)
                {
                    MessageBox.Show("Размер фото не должен превышать 300x200 пикселей!");
                    return;
                }
                selectedPhotoPath = ofd.FileName;
                ImgPhoto.Source = img;
            }
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            // 1. Валидация полей (обязательные требования из задания)
            if (string.IsNullOrWhiteSpace(TbArticle.Text) || string.IsNullOrWhiteSpace(TbName.Text))
            {
                MessageBox.Show("Заполните артикул и наименование!"); return;
            }

            if (!decimal.TryParse(TbCost.Text, out decimal cost) || cost < 0)
            {
                MessageBox.Show("Стоимость должна быть числом и не может быть отрицательной!"); return;
            }

            if (!int.TryParse(TbQuantity.Text, out int qty) || qty < 0)
            {
                MessageBox.Show("Минимальное количество не может быть отрицательным!"); return;
            }

            if (CbCategory.SelectedItem == null || CbManufacturer.SelectedItem == null)
            {
                MessageBox.Show("Выберите категорию и производителя!"); return;
            }

            try
            {
                using (SqlConnection conn = new SqlConnection(connStr))
                {
                    conn.Open();

                    // Получаем ID выбранных категории и производителя
                    int catId = GetIdFromTable("Category", "CategoryName", CbCategory.SelectedItem.ToString(), conn);
                    int manId = GetIdFromTable("Manufacturer", "ManufacturerName", CbManufacturer.SelectedItem.ToString(), conn);
                    // Поставщика для простоты возьмем первого (в реальной задаче нужен еще один ComboBox)
                    int supId = 1; 

                    string sql;
                    if (currentProduct == null) // ДОБАВЛЕНИЕ
                    {
                        sql = @"INSERT INTO Product (ProductArticleNumber, ProductName, ProductUnit, ProductCost, 
                                ProductMaximumDiscount, ProductManufacturerID, ProductSupplierID, ProductCategoryID, 
                                ProductCurrentDiscount, ProductQuantityInStock, ProductDescription, ProductPhoto)
                                VALUES (@art, @name, N'шт.', @cost, 15, @manId, @supId, @catId, @disc, @qty, @desc, @photo)";
                    }
                    else // РЕДАКТИРОВАНИЕ
                    {
                        sql = @"UPDATE Product SET ProductName=@name, ProductCost=@cost, ProductManufacturerID=@manId, 
                                ProductCategoryID=@catId, ProductCurrentDiscount=@disc, ProductQuantityInStock=@qty, 
                                ProductDescription=@desc, ProductPhoto=@photo 
                                WHERE ProductArticleNumber=@art";
                    }

                    using (SqlCommand cmd = new SqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@art", TbArticle.Text);
                        cmd.Parameters.AddWithValue("@name", TbName.Text);
                        cmd.Parameters.AddWithValue("@cost", cost);
                        cmd.Parameters.AddWithValue("@manId", manId);
                        cmd.Parameters.AddWithValue("@catId", catId);
                        cmd.Parameters.AddWithValue("@supId", supId);
                        cmd.Parameters.AddWithValue("@disc", int.Parse(TbDiscount.Text));
                        cmd.Parameters.AddWithValue("@qty", qty);
                        cmd.Parameters.AddWithValue("@desc", TbDesc.Text);

                        // Работа с фото
                        string photoName = currentProduct?.PhotoPath != null ? Path.GetFileName(currentProduct.PhotoPath) : "";
                        if (!string.IsNullOrEmpty(selectedPhotoPath))
                        {
                            photoName = Path.GetFileName(selectedPhotoPath);
                            string destPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, photoName);

                            // Если файл уже есть - удаляем старый (требование задания стр. 5)
                            if (File.Exists(destPath)) File.Delete(destPath);
                            File.Copy(selectedPhotoPath, destPath);
                        }
                        cmd.Parameters.AddWithValue("@photo", photoName);

                        cmd.ExecuteNonQuery();
                    }
                }

                MessageBox.Show("Данные успешно сохранены!");
                this.DialogResult = true; // Это закроет окно и вернет сигнал к обновлению списка
            }
            catch (Exception ex) { MessageBox.Show("Ошибка сохранения: " + ex.Message); }
        }

        private int GetIdFromTable(string table, string column, string value, SqlConnection conn)
        {
            using (var cmd = new SqlCommand($"SELECT {table}ID FROM {table} WHERE {column} = @v", conn))
            {
                cmd.Parameters.AddWithValue("@v", value);
                return (int)cmd.ExecuteScalar();
            }
        }

        
    }
}