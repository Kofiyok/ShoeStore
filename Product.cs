namespace ShoeStore
{
    public class Product
    {
        public string Article { get; set; }
        public string Name { get; set; }
        public string Category { get; set; }
        public string Description { get; set; }
        public string Manufacturer { get; set; }
        public decimal Cost { get; set; }
        public int Discount { get; set; }
        public int Quantity { get; set; }
        public string PhotoPath { get; set; }

        // Расчет итоговой цены
        public decimal FinalPrice => Cost * (1 - (decimal)Discount / 100);

        // Свойство для зачеркивания (видимость старой цены)
        public string PriceDecoration => Discount > 0 ? "Strikethrough" : "None";

        // Цвет фона в зависимости от условий задания
        public string BackgroundColor
        {
            get
            {
                if (Quantity == 0) return "#ADD8E6"; // Голубой (нет на складе)
                if (Discount > 15) return "#2E8B57"; // Темно-зеленый (высокая скидка)
                return "White";
            }
        }
    }
}