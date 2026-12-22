using VitalSync.People.Domain.Measurements;

namespace VitalSync.People.Application.Measurements;

public static class MeasurementFailures
{
    public static Failure NoValueOnDay()
    {
        var rule = new MeasurementMustExistOnDay(HasValueOnDay: false);
        return Failure.BusinessRule(rule.Code, rule.Message);
    }
}
