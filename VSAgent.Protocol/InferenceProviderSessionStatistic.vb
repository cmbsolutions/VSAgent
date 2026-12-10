Namespace InferenceProvider
    Public Class InferenceProviderSessionStatistic
        Property Id As Integer
        Property TotalDuration As Int64
        Property LoadDuration As Int64
        Property PromptEvalCount As Int64
        Property PromptEvalDuration As Int64
        Property EvalCount As Int64
        Property EvalDuration As Int64
        Property PromptTokenCount As Integer
        Property CachedTokenCount As Integer
        Property TotalTokenCount As Integer
    End Class
End Namespace
