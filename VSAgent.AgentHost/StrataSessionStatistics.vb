Imports System.Text
Imports Newtonsoft.Json.Linq
Imports VSAgent.Protocol.InferenceProvider

Namespace Strata

    Public Class StrataSessionStatistics
        Implements IInferenceProviderSessionStatistics

        Private _statistics As List(Of InferenceProviderSessionStatistic)
        Public Property ContextLength As Integer = 0

        Public Property Statistics As List(Of InferenceProviderSessionStatistic) Implements IInferenceProviderSessionStatistics.Statistics
            Get
                Return _statistics
            End Get
            Set(value As List(Of InferenceProviderSessionStatistic))
                _statistics = value
            End Set
        End Property

        Sub New()
            _statistics = New List(Of InferenceProviderSessionStatistic)
        End Sub

        Public Sub AddStatistic(statisticsData As JObject) Implements IInferenceProviderSessionStatistics.AddStatistic
            _statistics.Add(New InferenceProviderSessionStatistic With {
                    .Id = _statistics.Count,
                    .TotalDuration = statisticsData.Value(Of Int64?)("total_duration").GetValueOrDefault(0),
                    .LoadDuration = statisticsData.Value(Of Int64?)("load_duration").GetValueOrDefault(0),
                    .PromptEvalCount = statisticsData.Value(Of Int64?)("prompt_n").GetValueOrDefault(0),
                    .PromptEvalDuration = statisticsData.Value(Of Int64?)("prompt_eval_duration").GetValueOrDefault(0),
                    .EvalCount = statisticsData.Value(Of Int64?)("eval_count").GetValueOrDefault(0),
                    .EvalDuration = statisticsData.Value(Of Int64?)("eval_duration").GetValueOrDefault(0),
                    .PromptTokenCount = statisticsData.Value(Of Integer?)("prompt_token_count").GetValueOrDefault(0),
                    .TotalTokenCount = statisticsData.Value(Of Integer?)("total_token_count").GetValueOrDefault(0),
                    .CachedTokenCount = statisticsData.Value(Of Integer?)("cached_token_count").GetValueOrDefault(0)
                    })
        End Sub

        Public Overrides Function ToString() As String Implements IInferenceProviderSessionStatistics.ToString
            Dim builder As New StringBuilder

            Dim TotalPromptEvalCount = _statistics.Sum(Function(s) s.PromptEvalCount)
            Dim TotalPromptEvalDuration = _statistics.Sum(Function(s) s.PromptEvalDuration)
            Dim tpedtimespan As TimeSpan = TimeSpan.FromMicroseconds(TotalPromptEvalDuration \ 1000)
            Dim ttps = TotalPromptEvalCount / tpedtimespan.TotalSeconds
            Dim LastPromptEvalCount = _statistics.LastOrDefault()?.PromptEvalCount
            Dim LastPromptEvalDuration = _statistics.LastOrDefault()?.PromptEvalDuration
            Dim tps = If(LastPromptEvalDuration.HasValue AndAlso LastPromptEvalDuration.Value > 0, LastPromptEvalCount / TimeSpan.FromMicroseconds(LastPromptEvalDuration.Value \ 1000).TotalSeconds, 0)

            Dim TotalOutputEvalCount = _statistics.Sum(Function(s) s.EvalCount)
            Dim TotalOutputEvalDuration = _statistics.Sum(Function(s) s.EvalDuration)
            Dim toedtimespan As TimeSpan = TimeSpan.FromMicroseconds(TotalOutputEvalDuration \ 1000)
            Dim tots = TotalOutputEvalCount / toedtimespan.TotalSeconds
            Dim LastOutputEvalCount = _statistics.LastOrDefault()?.EvalCount
            Dim LastOutputEvalDuration = _statistics.LastOrDefault()?.EvalDuration
            Dim ots = If(LastOutputEvalDuration.HasValue AndAlso LastOutputEvalDuration.Value > 0, LastOutputEvalCount / TimeSpan.FromMicroseconds(LastOutputEvalDuration.Value \ 1000).TotalSeconds, 0)


            Dim last = _statistics.LastOrDefault()
            Dim percentage As Double = 0.0
            If last IsNot Nothing AndAlso ContextLength > 0 Then
                Dim usedTokens = last.TotalTokenCount

                percentage = usedTokens / CDbl(ContextLength) * 100.0
            End If

            Return $"Prompt Total: {TotalPromptEvalCount}T, Last: {tps:F3}T/s, avg: {ttps:F3}T/s. | Output Total: {TotalOutputEvalCount}T, Last: {ots:F3}T/s, avg: {tots:F3}T/s. | Context: {percentage:F2}%"
        End Function
    End Class


End Namespace