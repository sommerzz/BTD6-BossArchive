using System;
using System.Linq;

namespace BossArchive;

// The menu and the list share the same tab, year and completion filters.
internal sealed class BossFilter
{
    readonly Event[] matches;
    public BossFilter(Event[] available,int category,int year)
    {
        matches=available.Where(e=>(e.source=="Map only")== (category==1) &&
            (year==0 || e.LocalStart.Year==year))
            .OrderBy(e=>e.source=="Open Data"?0:1).ThenByDescending(e=>e.start).ToArray();
    }
    public Event[] Select(string name)=>string.IsNullOrEmpty(name)?matches:
        matches.Where(e=>string.Equals(name,e.boss,StringComparison.OrdinalIgnoreCase)).ToArray();
}
