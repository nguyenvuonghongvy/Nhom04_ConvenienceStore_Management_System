using System;
using System.Collections.Generic;
using System.Linq;

namespace convenience_store_main.Models
{
    public class CheckoutViewModel
    {
        public long IdCustomer { get; set; }

        public long IdStore { get; set; }

        public string Note { get; set; }

        public string PaymentMethod { get; set; }

        public string Address { get; set; }

        public List<Cart> CartItems { get; set; }

        public decimal Subtotal
        {
            get
            {
                if (CartItems != null)
                    return CartItems.Sum(c => c.Total);
                return 0;
            }
        }

        public decimal Discount { get; set; } = 0;

        public decimal Total
        {
            get { return Subtotal - Discount; }
        }
    }
}
