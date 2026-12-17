using System.Collections.Generic;

namespace CampusRx.Core
{
    /// <summary>
    /// Which classes (day + course id) the player has already attended, so one class can't be attended twice.
    /// Owned by <see cref="SaveService"/> and stored in the save file.
    /// </summary>
    public sealed class AttendanceLog
    {
        readonly List<AttendanceRecord> records = new List<AttendanceRecord>();

        public IReadOnlyList<AttendanceRecord> Records => records;

        public bool Has(int day, string courseId)
        {
            for (int i = 0; i < records.Count; i++)
                if (records[i].day == day && records[i].courseId == courseId)
                    return true;
            return false;
        }

        public void Add(int day, string courseId)
        {
            if (!Has(day, courseId))
                records.Add(new AttendanceRecord(day, courseId));
        }

        /// <summary>Drop records from days before <paramref name="firstDayToKeep"/>.</summary>
        public void PruneBefore(int firstDayToKeep) => records.RemoveAll(r => r.day < firstDayToKeep);

        public void Clear() => records.Clear();

        public void CopyTo(List<AttendanceRecord> target)
        {
            target.Clear();
            target.AddRange(records);
        }

        public void LoadFrom(List<AttendanceRecord> source)
        {
            records.Clear();
            if (source == null)
                return;
            foreach (var r in source)
                if (!string.IsNullOrEmpty(r.courseId))
                    records.Add(r);
        }
    }
}
