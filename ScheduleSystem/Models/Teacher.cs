using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ScheduleSystem.Models
{
    public class Teacher
    {
        public int Id { get; set; }
        public string FullName { get; set; }

        // Тут позже добавим рабочие дни (WorksMonday, WorksTuesday...), когда дойдем до алгоритма

        public override string ToString()
        {
            return FullName;
        }
    }
}