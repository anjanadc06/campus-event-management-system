using CampusEvents.Models;

namespace CampusEvents.Pages;

/// <summary>Data passed to the _EventCard partial view.</summary>
public record EventCardVm(Event Event, int SeatsTaken);
