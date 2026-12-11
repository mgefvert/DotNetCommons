namespace DotNetCommons.ClockJobs;

public interface IClockJob
{
    public Task Run(JobContext context);
}