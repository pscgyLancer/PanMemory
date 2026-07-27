namespace PanMemory.Domain.Services;

public interface IWorkdayCalendar
{
    bool IsWorkday(DateTime date);
    DateTime NextWorkday(DateTime from);
}
