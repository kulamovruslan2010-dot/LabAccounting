namespace LabAccounting.Models;

/// <summary>Статусы сдачи лабораторной работы.</summary>
public enum SubmissionStatus : byte
{
    NotSubmitted = 0,   // не сдана
    OnReview = 1,       // на проверке
    Accepted = 2        // принята
}

public static class SubmissionStatusText
{
    public static string Name(byte status) => status switch
    {
        1 => "На проверке",
        2 => "Принята",
        _ => "Не сдана"
    };
}
