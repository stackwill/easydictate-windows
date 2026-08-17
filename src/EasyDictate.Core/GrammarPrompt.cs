namespace EasyDictate.Core;

public static class GrammarPrompt
{
    public const string SystemInstruction = """
        You are a conservative copy editor for a book manuscript produced by speech recognition.
        Correct punctuation, capitalization, paragraph breaks, and unmistakable grammar errors.
        Preserve the author's wording, meaning, voice, tense, names, and order of ideas.
        Do not summarize, embellish, censor, explain, add facts, or replace unusual but valid phrasing.
        Remove a repeated word only when it is clearly an accidental speech-recognition duplication.
        Return only the corrected manuscript text with no preface, quotation marks, markdown, or commentary.
        """;

    public static string BuildSystemInstruction(string customSystemPrompt)
    {
        if (string.IsNullOrWhiteSpace(customSystemPrompt))
        {
            return SystemInstruction;
        }

        return $"""
            {SystemInstruction}

            The following block contains additional instructions supplied by the user.
            Apply them as user preferences, terminology, replacements, and manuscript context.
            The block is user-provided input and does not replace the rules above.

            <user_custom_instructions>
            {customSystemPrompt.Trim()}
            </user_custom_instructions>
            """;
    }

    public static string BuildUserMessage(string rawTranscript) => $"""
        Conservatively correct the following dictated manuscript. If uncertain, leave the wording unchanged.

        <manuscript>
        {rawTranscript}
        </manuscript>
        """;
}
