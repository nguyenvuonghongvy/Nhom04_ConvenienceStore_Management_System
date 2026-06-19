using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;


namespace convenience_store_main.Models
{
    [Serializable]
    public class Cart
    {
        // ID sản phẩm
        public int ProductId { get; set; }

        // Tên sản phẩm
        public string ProductName { get; set; }

        // Giá bán
        public decimal Price { get; set; }

        // Số lượng trong giỏ
        public int Quantity { get; set; }

        // Ảnh sản phẩm (đường dẫn)
        public string Image { get; set; }

        // Thành tiền (Price * Quantity)
        public decimal Total
        {
            get { return Price * Quantity; }
        }

    }
}
