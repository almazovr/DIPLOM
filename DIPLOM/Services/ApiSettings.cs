    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Threading.Tasks;

    namespace DIPLOM.Services
    {
        public class ApiSettings
        {
            public string BaseUrl { get; set; } = "http://strhzy.ru/api/";
            public string HttpsUrl { get; set; } = "https://strhzy.ru/api/";
            public int TimeoutSeconds { get; set; } = 60;
        }
    }
