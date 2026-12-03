namespace DutySetter.Domain.Validation;

public record ValidationIssue(string FieldPath, string Value, string MessageKo);
