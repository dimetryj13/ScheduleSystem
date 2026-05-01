using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ScheduleSystem.Models
{
    public class Group
    {
        // Названия свойств должны быть понятными
        public string Name { get; set; }      // Например: "КР-151" (это и ID, и название у тебя)
        public int StudentCount { get; set; } // Количество студентов
                                              // public bool IsActive { get; set; } // Если будем использовать твой флаг актуальности

        // Переопределим метод ToString, чтобы в выпадающих списках писалось красивое название
        public override string ToString()
        {
            return Name;
        }
    }
}
