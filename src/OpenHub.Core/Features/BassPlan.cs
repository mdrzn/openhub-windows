using System.Text.Json.Serialization;

namespace OpenHub.Core.Features;
public record BassPlan([property: JsonRequired] int Day, [property: JsonRequired] int Night)
{
    public byte At(TimeOnly time)
    {
        if(Day is <0 or >100 || Night is <0 or >100)throw new InvalidDataException("Invalid bass level.");
        return (byte)(time.Hour is >=9 and <23 ? Day:Night);
    }
}
