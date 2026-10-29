using UnityEngine;
using UnityEngine.Timeline;

namespace Ritual
{
    /// <summary>Labels a section start on the Timeline (marker name shows in the marker track).</summary>
    public class SectionMarker : Marker
    {
        public string title;
        [TextArea] public string notes;
    }
}
