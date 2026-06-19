using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace convenience_store_main.Models
{
    public class MyOrderViewModel
    {
        public long Id { get; set; }
        public string Code { get; set; }
        public DateTime SoldAt { get; set; }
        public decimal Total { get; set; }
        public string Status { get; set; }
    }
}