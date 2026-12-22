namespace CampusRx.Album
{
    /// <summary>One photo in the album: which moment, when, and its file (index in the album folder).</summary>
    public sealed class AlbumPhoto
    {
        public int index;
        public string id;
        public int day;
        public int semester;

        /// <summary>Saved as "index|id|day|semester".</summary>
        public string Encode() => index + "|" + id + "|" + day + "|" + semester;

        public static AlbumPhoto Decode(string s)
        {
            var p = s.Split('|');
            if (p.Length < 4 || !int.TryParse(p[0], out int i) || !int.TryParse(p[2], out int d) || !int.TryParse(p[3], out int sem)) return null;
            return new AlbumPhoto { index = i, id = p[1], day = d, semester = sem };
        }
    }
}
