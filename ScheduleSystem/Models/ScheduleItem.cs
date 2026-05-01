namespace ScheduleSystem.Models
{
    public class ScheduleItem
    {
        public int ID { get; set; }
        public string GroupName { get; set; }
        public int DayOfWeek { get; set; }
        public int PairNumber { get; set; }
        public int WeekType { get; set; }
        public string SubjectName { get; set; }
        public string TeacherName { get; set; }
        public string RoomNumber { get; set; }
    }
}