using System;

namespace CampusRx.Core
{
    /// <summary>One attended class: the game day it happened on and the course id.</summary>
    [Serializable]
    public struct AttendanceRecord
    {
        public int day;
        public string courseId;

        public AttendanceRecord(int day, string courseId)
        {
            this.day = day;
            this.courseId = courseId;
        }
    }
}
