using Microsoft.AspNetCore.Antiforgery;
using System.Security;
public class VueMaintenanceController(
    SessionUser _sessionUser,
    UpdateWishcount _updateWishCount,
    IAntiforgery _antiforgery,
    IHttpContextAccessor _httpContextAccessor,
    RelationErrors _relationErrors,
    MeilisearchReIndexAllQuestions _meilisearchReIndexAllQuestions,
    MeilisearchReIndexPages _meilisearchReIndexPages,
    MeilisearchReIndexUser _meilisearchReIndexUser,
    UserWritingRepo _userWritingRepo,
    UserReadingRepo _userReadingRepo,
    AnswerRepo _answerRepo,
    RunningJobRepo _runningJobRepo,
    MmapCacheStatusService _mmapCacheStatusService,
    AiModelRegistry _aiModelRegistry,
    AiModelWhitelistRepo _aiModelWhitelistRepo,
    AiUsageLogRepo _aiUsageLogRepo,
    DbSettingsRepo _dbSettingsRepo) : ApiBaseController
{
    public readonly record struct VueMaintenanceResult(bool Success, string Data);

    public readonly record struct ActiveSessionsResponse(int LoggedInUserCount, int AnonymousUserCount);

    public readonly record struct JobSystemStatusResponse(
        List<InMemoryJobResponse> InMemoryJobs,
        List<DatabaseJobResponse> DatabaseJobs,
        JobSummaryResponse Summary);

    public readonly record struct InMemoryJobResponse(
        string JobTrackingId,
        string Status,
        string Message,
        string OperationName);

    public readonly record struct DatabaseJobResponse(
        int Id,
        string Name,
        string StartedAt,
        string Duration,
        bool IsStuck,
        double DurationHours);

    public readonly record struct JobSummaryResponse(
        int TotalInMemory,
        int TotalInDatabase,
        int RunningInMemory,
        int CompletedInMemory,
        int FailedInMemory,
        int StuckInDatabase);

    [AccessOnlyAsAdmin]
    [HttpGet]
    public VueMaintenanceResult Get()
    {
        if (_sessionUser.IsInstallationAdmin)
        {
            var tokens = _antiforgery.GetAndStoreTokens(HttpContext);
            Response.Cookies.Append("X-CSRF-TOKEN", tokens.RequestToken,
                new CookieOptions { HttpOnly = true });

            return new VueMaintenanceResult
            {
                Success = true,
                Data = tokens.RequestToken
            };
        }

        throw new SecurityException("Not allowed");
    }

    [AccessOnlyAsAdmin]
    [ValidateAntiForgeryToken]
    [HttpPost]
    public VueMaintenanceResult RecalculateAllKnowledgeItems()
    {
        var jobTrackingId = JobTracking.CreateJob("RecalculateKnowledgeItems");

        JobScheduler.StartImmediately_RecalculateKnowledgeItems(jobTrackingId);

        return new VueMaintenanceResult
        {
            Success = true,
            Data = jobTrackingId
        };
    }

    [AccessOnlyAsAdmin]
    [ValidateAntiForgeryToken]
    [HttpPost]
    public VueMaintenanceResult CalcAggregatedValuesQuestions()
    {
        var jobTrackingId = JobTracking.CreateJob("CalcAggregatedValues");

        JobScheduler.StartImmediately_CalcAggregatedValues(jobTrackingId);

        return new VueMaintenanceResult
        {
            Success = true,
            Data = jobTrackingId
        };
    }

    [ValidateAntiForgeryToken]
    [HttpPost]
    public VueMaintenanceResult UpdateUserReputationAndRankings()
    {
        var jobTrackingId = JobTracking.CreateJob("UpdateUserReputation");

        JobScheduler.StartImmediately_UpdateUserReputation(jobTrackingId);

        return new VueMaintenanceResult
        {
            Success = true,
            Data = jobTrackingId
        };
    }

    [AccessOnlyAsAdmin]
    [ValidateAntiForgeryToken]
    [HttpPost]
    public VueMaintenanceResult UpdateUserWishCount()
    {
        _updateWishCount.Run();

        return new VueMaintenanceResult
        {
            Success = true,
            Data = "Wish knowledge answer probability has been updated."
        };
    }

    [AccessOnlyAsAdmin]
    [ValidateAntiForgeryToken]
    [HttpPost]
    public VueMaintenanceResult DeleteUser([FromForm] int userId)
    {
        _userWritingRepo.DeleteFromAllTables(userId);

        return new VueMaintenanceResult
        {
            Success = true,
            Data = "The user has been deleted."
        };
    }

    /// <summary>
    /// Add tokens to a user's balance (subscription or paid)
    /// </summary>
    [AccessOnlyAsAdmin]
    [ValidateAntiForgeryToken]
    [HttpPost]
    public VueMaintenanceResult AddTokensToUser(
        [FromForm] int userId,
        [FromForm] int amount,
        [FromForm] string tokenType)
    {
        var user = _userReadingRepo.GetById(userId);
        if (user == null)
        {
            return new VueMaintenanceResult { Success = false, Data = $"User with ID {userId} not found" };
        }

        if (amount <= 0)
        {
            return new VueMaintenanceResult { Success = false, Data = "Amount must be greater than 0" };
        }

        if (tokenType == "subscription")
        {
            user.SubscriptionTokensBalance += amount;
        }
        else if (tokenType == "paid")
        {
            user.PaidTokensBalance += amount;
        }
        else
        {
            return new VueMaintenanceResult { Success = false, Data = "Invalid token type. Use 'subscription' or 'paid'" };
        }

        _userWritingRepo.Update(user);

        // Update the cache
        var userCacheItem = EntityCache.GetUserByIdNullable(userId);
        if (userCacheItem != null)
        {
            userCacheItem.SubscriptionTokensBalance = user.SubscriptionTokensBalance;
            userCacheItem.PaidTokensBalance = user.PaidTokensBalance;
        }

        return new VueMaintenanceResult
        {
            Success = true,
            Data = $"Added {amount} {tokenType} tokens to user {user.Name} (ID: {userId}). New balance: Subscription={user.SubscriptionTokensBalance}, Paid={user.PaidTokensBalance}"
        };
    }

    [AccessOnlyAsAdmin]
    [ValidateAntiForgeryToken]
    [HttpPost]
    public VueMaintenanceResult MeiliReIndexAllQuestions()
    {
        var jobTrackingId = JobTracking.CreateJob("MeiliReIndexQuestions");

        JobScheduler.StartImmediately_ReindexAllQuestions(jobTrackingId);

        return new VueMaintenanceResult
        {
            Success = true,
            Data = jobTrackingId
        };
    }


    [AccessOnlyAsAdmin]
    [ValidateAntiForgeryToken]
    [HttpPost]
    public async Task<VueMaintenanceResult> MeiliReIndexAllQuestionsCache()
    {
        try
        {
            await _meilisearchReIndexAllQuestions.RunCache();

            return new VueMaintenanceResult
            {
                Success = true,
                Data = "Questions cache has been re-indexed successfully."
            };
        }
        catch (Exception ex)
        {
            return new VueMaintenanceResult
            {
                Success = false,
                Data = $"Error: {ex.Message}"
            };
        }
    }

    [AccessOnlyAsAdmin]
    [ValidateAntiForgeryToken]
    [HttpPost]
    public VueMaintenanceResult MeiliReIndexAllPages()
    {
        var jobTrackingId = JobTracking.CreateJob("MeiliReIndexPages");

        JobScheduler.StartImmediately_MeiliReIndexPages(jobTrackingId);

        return new VueMaintenanceResult
        {
            Success = true,
            Data = jobTrackingId
        };
    }

    [AccessOnlyAsAdmin]
    [ValidateAntiForgeryToken]
    [HttpPost]
    public async Task<VueMaintenanceResult> MeiliReIndexAllPagesCache()
    {
        try
        {
            await _meilisearchReIndexPages.RunCache();

            return new VueMaintenanceResult
            {
                Success = true,
                Data = "Pages cache has been re-indexed successfully."
            };
        }
        catch (Exception ex)
        {
            return new VueMaintenanceResult
            {
                Success = false,
                Data = $"Error: {ex.Message}"
            };
        }
    }

    [AccessOnlyAsAdmin]
    [ValidateAntiForgeryToken]
    [HttpPost]
    public VueMaintenanceResult MeiliReIndexAllUsers()
    {
        var jobTrackingId = JobTracking.CreateJob("MeiliReIndexUsers");

        JobScheduler.StartImmediately_MeiliReIndexUsers(jobTrackingId);

        return new VueMaintenanceResult
        {
            Success = true,
            Data = jobTrackingId
        };
    }

    [AccessOnlyAsAdmin]
    [ValidateAntiForgeryToken]
    [HttpPost]
    public async Task<VueMaintenanceResult> MeiliReIndexAllUsersCache()
    {
        try
        {
            await _meilisearchReIndexUser.RunAllCache();

            return new VueMaintenanceResult
            {
                Success = true,
                Data = "Users cache has been re-indexed successfully."
            };
        }
        catch (Exception ex)
        {
            return new VueMaintenanceResult
            {
                Success = false,
                Data = $"Error: {ex.Message}"
            };
        }
    }

    [AccessOnlyAsAdmin]
    [ValidateAntiForgeryToken]
    [HttpPost]
    public VueMaintenanceResult CheckForDuplicateInteractionNumbers()
    {
        var duplicates = _answerRepo.GetAll()
            .Where(answer => answer.QuestionViewGuid != Guid.Empty)
            .GroupBy(answer => new { answer.QuestionViewGuid, answer.InteractionNumber })
            .Where(group => group.Skip(1).Any())
            .SelectMany(group => group)
            .ToList();

        var message = duplicates.Any() ? "There are duplicates." : "There are no duplicates.";

        return new VueMaintenanceResult
        {
            Success = true,
            Data = message
        };
    }

    //Tools
    [AccessOnlyAsAdmin]
    [ValidateAntiForgeryToken]
    [HttpPost]
    public VueMaintenanceResult Throw500()
    {
        throw new Exception("Some random exception");
    }

    [AccessOnlyAsAdmin]
    [ValidateAntiForgeryToken]
    [HttpPost]
    public VueMaintenanceResult ReloadListFromIgnoreCrawlers()
    {
        if (_httpContextAccessor.HttpContext.Request.IsLocal())
        {
            IgnoreLog.LoadNewList();

            return new VueMaintenanceResult
            {
                Success = true,
                Data = "The list is being reloaded."
            };
        }

        return new VueMaintenanceResult
        {
            Success = true,
            Data = "You are not authorized to reload the list."
        };
    }

    [AccessOnlyAsAdmin]
    [ValidateAntiForgeryToken]
    [HttpPost]
    public VueMaintenanceResult Start100TestJobs()
    {
        JobScheduler.StartImmediately<TestJobCacheInitializer>();

        return new VueMaintenanceResult
        {
            Success = true,
            Data = "Started 100 test jobs."
        };
    }

    [AccessOnlyAsAdmin]
    [ValidateAntiForgeryToken]
    [HttpPost]
    public VueMaintenanceResult PollingTest5s()
    {
        var jobTrackingId = JobTracking.CreateJob("PollingTest5s");

        _ = Task.Run(async () =>
        {
            try
            {
                JobTracking.UpdateJobStatus(jobTrackingId, JobStatus.Running, "Starting 5-second polling test...", "Polling Test 5s");
                await Task.Delay(1000);

                JobTracking.UpdateJobStatus(jobTrackingId, JobStatus.Running, "Test running (20% complete)...", "Polling Test 5s");
                await Task.Delay(1000);

                JobTracking.UpdateJobStatus(jobTrackingId, JobStatus.Running, "Test running (40% complete)...", "Polling Test 5s");
                await Task.Delay(1000);

                JobTracking.UpdateJobStatus(jobTrackingId, JobStatus.Running, "Test running (60% complete)...", "Polling Test 5s");
                await Task.Delay(1000);

                JobTracking.UpdateJobStatus(jobTrackingId, JobStatus.Running, "Test running (80% complete)...", "Polling Test 5s");
                await Task.Delay(1000);

                JobTracking.UpdateJobStatus(jobTrackingId, JobStatus.Completed, "5-second polling test completed successfully!", "Polling Test 5s");
            }
            catch (Exception ex)
            {
                JobTracking.UpdateJobStatus(jobTrackingId, JobStatus.Failed, $"Test failed: {ex.Message}", "Polling Test 5s");
            }
        });

        return new VueMaintenanceResult
        {
            Success = true,
            Data = jobTrackingId
        };
    }

    [AccessOnlyAsAdmin]
    [ValidateAntiForgeryToken]
    [HttpPost]
    public VueMaintenanceResult PollingTest30s()
    {
        var jobTrackingId = JobTracking.CreateJob("PollingTest30s");

        _ = Task.Run(async () =>
        {
            try
            {
                JobTracking.UpdateJobStatus(jobTrackingId, JobStatus.Running, "Starting 30-second polling test...", "Polling Test 30s");

                for (int i = 1; i <= 30; i++)
                {
                    JobTracking.UpdateJobStatus(jobTrackingId, JobStatus.Running, $"Test running ({i}/30 seconds)...", "Polling Test 30s");
                    await Task.Delay(1000);
                }

                JobTracking.UpdateJobStatus(jobTrackingId, JobStatus.Completed, "30-second polling test completed successfully!", "Polling Test 30s");
            }
            catch (Exception ex)
            {
                JobTracking.UpdateJobStatus(jobTrackingId, JobStatus.Failed, $"Test failed: {ex.Message}", "Polling Test 30s");
            }
        });

        return new VueMaintenanceResult
        {
            Success = true,
            Data = jobTrackingId
        };
    }

    [AccessOnlyAsAdmin]
    [ValidateAntiForgeryToken]
    [HttpPost]
    public VueMaintenanceResult PollingTest120s()
    {
        var jobTrackingId = JobTracking.CreateJob("PollingTest120s");

        _ = Task.Run(async () =>
        {
            try
            {
                JobTracking.UpdateJobStatus(jobTrackingId, JobStatus.Running, "Starting 120-second polling test...", "Polling Test 120s");

                for (int i = 1; i <= 120; i++)
                {
                    var phase = i <= 40 ? "Phase 1" : i <= 80 ? "Phase 2" : "Phase 3";
                    JobTracking.UpdateJobStatus(jobTrackingId, JobStatus.Running, $"{phase}: Test running ({i}/120 seconds)...", "Polling Test 120s");
                    await Task.Delay(1000);
                }

                JobTracking.UpdateJobStatus(jobTrackingId, JobStatus.Completed, "120-second polling test completed successfully!", "Polling Test 120s");
            }
            catch (Exception ex)
            {
                JobTracking.UpdateJobStatus(jobTrackingId, JobStatus.Failed, $"Test failed: {ex.Message}", "Polling Test 120s");
            }
        });

        return new VueMaintenanceResult
        {
            Success = true,
            Data = jobTrackingId
        };
    }

    [AccessOnlyAsAdmin]
    [ValidateAntiForgeryToken]
    [HttpPost]
    public JobStatusResponse GetJobStatus(string jobTrackingId)
    {
        return JobTracking.GetJobStatus(jobTrackingId);
    }

    [AccessOnlyAsAdmin]
    [ValidateAntiForgeryToken]
    [HttpPost]
    public IEnumerable<JobStatusResponse> GetAllRunningJobs()
    {
        return JobTracking.GetAllActiveJobs();
    }

    [AccessOnlyAsAdmin]
    [ValidateAntiForgeryToken]
    [HttpPost]
    public JobSystemStatusResponse GetJobSystemStatus()
    {
        var inMemoryJobs = JobTracking.GetAllActiveJobs().ToList();
        var dbJobs = _runningJobRepo.GetAllRunningJobs();

        var inMemoryJobResponses = inMemoryJobs.Select(job => new InMemoryJobResponse(
            job.JobTrackingId,
            job.Status.ToString(),
            job.Message,
            job.OperationName
        )).ToList();

        var databaseJobResponses = dbJobs.Select(job =>
        {
            var duration = DateTimeX.Now() - job.StartAt;
            return new DatabaseJobResponse(
                job.Id,
                job.Name,
                job.StartAt.ToString("yyyy-MM-dd HH:mm:ss"),
                duration.ToString(@"dd\.hh\:mm\:ss"),
                duration.TotalHours > 2,
                Math.Round(duration.TotalHours, 1)
            );
        }).ToList();

        var summary = new JobSummaryResponse(
            inMemoryJobs.Count,
            dbJobs.Count,
            inMemoryJobs.Count(j => j.Status == JobStatus.Running),
            inMemoryJobs.Count(j => j.Status == JobStatus.Completed),
            inMemoryJobs.Count(j => j.Status == JobStatus.Failed),
            dbJobs.Count(j => (DateTimeX.Now() - j.StartAt).TotalHours > 2)
        );

        return new JobSystemStatusResponse(inMemoryJobResponses, databaseJobResponses, summary);
    }

    [AccessOnlyAsAdmin]
    [ValidateAntiForgeryToken]
    [HttpPost]
    public VueMaintenanceResult ClearJob([FromForm] string jobTrackingId)
    {
        var success = JobTracking.ClearJob(jobTrackingId);

        return new VueMaintenanceResult
        {
            Success = success,
            Data = success ? "Job cleared successfully." : "Job not found or could not be cleared."
        };
    }

    [AccessOnlyAsAdmin]
    [ValidateAntiForgeryToken]
    [HttpPost]
    public VueMaintenanceResult ClearAllJobs()
    {
        var clearedCount = JobTracking.ClearAllJobs();

        return new VueMaintenanceResult
        {
            Success = true,
            Data = $"Cleared {clearedCount} job(s)."
        };
    }

    [AccessOnlyAsAdmin]
    [ValidateAntiForgeryToken]
    [HttpPost]
    public List<DatabaseJobResponse> GetDatabaseRunningJobs()
    {
        var jobs = _runningJobRepo.GetAllRunningJobs();

        return jobs.Select(job =>
        {
            var duration = DateTimeX.Now() - job.StartAt;
            return new DatabaseJobResponse(
                job.Id,
                job.Name,
                job.StartAt.ToString("yyyy-MM-dd HH:mm:ss"),
                duration.ToString(@"dd\.hh\:mm\:ss"),
                duration.TotalHours > 2,
                Math.Round(duration.TotalHours, 1)
            );
        }).ToList();
    }

    [AccessOnlyAsAdmin]
    [ValidateAntiForgeryToken]
    [HttpPost]
    public VueMaintenanceResult ClearStuckJobs([FromForm] double maxHours = 2.0)
    {
        try
        {
            _runningJobRepo.RemoveStuckJobs(maxHours);
            return new VueMaintenanceResult
            {
                Success = true,
                Data = $"Cleared jobs running longer than {maxHours} hours."
            };
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error clearing stuck jobs");
            return new VueMaintenanceResult
            {
                Success = false,
                Data = $"Error: {ex.Message}"
            };
        }
    }

    [AccessOnlyAsAdmin]
    [ValidateAntiForgeryToken]
    [HttpPost]
    public VueMaintenanceResult ClearDatabaseJobs()
    {
        try
        {
            _runningJobRepo.TruncateTable();
            return new VueMaintenanceResult
            {
                Success = true,
                Data = "All database running jobs cleared."
            };
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error clearing database jobs");
            return new VueMaintenanceResult
            {
                Success = false,
                Data = $"Error: {ex.Message}"
            };
        }
    }

    [AccessOnlyAsAdmin]
    [ValidateAntiForgeryToken]
    [HttpPost]
    public VueMaintenanceResult ClearJobById([FromForm] int jobId)
    {
        try
        {
            _runningJobRepo.RemoveJobById(jobId);
            return new VueMaintenanceResult
            {
                Success = true,
                Data = $"Job with ID {jobId} has been cleared."
            };
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error clearing job by ID {JobId}", jobId);
            return new VueMaintenanceResult
            {
                Success = false,
                Data = $"Error: {ex.Message}"
            };
        }
    }

    [AccessOnlyAsAdmin]
    [ValidateAntiForgeryToken]
    [HttpPost]
    public VueMaintenanceResult ClearJobsByIds([FromForm] string jobIds)
    {
        try
        {
            // Parse comma-separated job IDs
            var ids = jobIds.Split(',', StringSplitOptions.RemoveEmptyEntries)
                            .Select(id => int.Parse(id.Trim()))
                            .ToList();

            var removedCount = _runningJobRepo.RemoveJobsByIds(ids);
            return new VueMaintenanceResult
            {
                Success = true,
                Data = $"Removed {removedCount} job(s) out of {ids.Count} requested."
            };
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error clearing jobs by IDs {JobIds}", jobIds);
            return new VueMaintenanceResult
            {
                Success = false,
                Data = $"Error: {ex.Message}"
            };
        }
    }

    [AccessOnlyAsAdmin]
    [ValidateAntiForgeryToken]
    [HttpPost]
    public async Task<VueMaintenanceResult> GetQuartzJobs()
    {
        try
        {
            var quartzJobs = await JobScheduler.GetQuartzJobsInfo();
            return new VueMaintenanceResult
            {
                Success = true,
                Data = Newtonsoft.Json.JsonConvert.SerializeObject(quartzJobs)
            };
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error getting Quartz jobs");
            return new VueMaintenanceResult
            {
                Success = false,
                Data = $"Error: {ex.Message}"
            };
        }
    }

    [AccessOnlyAsAdmin]
    [ValidateAntiForgeryToken]
    [HttpPost]
    public async Task<VueMaintenanceResult> InterruptQuartzJob([FromForm] string jobName, [FromForm] string jobGroup = null)
    {
        try
        {
            var success = await JobScheduler.InterruptJob(jobName, jobGroup);
            return new VueMaintenanceResult
            {
                Success = success,
                Data = success ? $"Job '{jobName}' interrupted successfully." : $"Failed to interrupt job '{jobName}'."
            };
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error interrupting Quartz job {JobName}", jobName);
            return new VueMaintenanceResult
            {
                Success = false,
                Data = $"Error: {ex.Message}"
            };
        }
    }

    [AccessOnlyAsAdmin]
    [HttpGet]
    public ActiveSessionsResponse GetActiveSessions()
    {
        var loggedInUserCount = LoggedInSessionStore.GetLoggedInUsersActiveWithin(TimeSpan.FromMinutes(5));
        var anonymousCount = LoggedInSessionStore.GetAnonymousActiveWithin(TimeSpan.FromMinutes(1));
        return new ActiveSessionsResponse(loggedInUserCount, anonymousCount);
    }

    [AccessOnlyAsAdmin]
    [ValidateAntiForgeryToken]
    [HttpPost]
    public VueMaintenanceResult RemoveAdminRights()
    {
        _sessionUser.IsInstallationAdmin = false;

        return new VueMaintenanceResult
        {
            Success = true,
            Data = ""
        };
    }

    [AccessOnlyAsAdmin]
    [ValidateAntiForgeryToken]
    [HttpPost]
    public VueMaintenanceResult ClearCache()
    {
        // Clear various caches
        EntityCache.Clear();

        return new VueMaintenanceResult
        {
            Success = true,
            Data = "Cache has been cleared."
        };
    }

    [AccessOnlyAsAdmin]
    [ValidateAntiForgeryToken]
    [HttpPost]
    public RelationErrorsResult GetRelationErrors()
    {
        // First check if we have cached results from async analysis
        if (RelationErrorsCache.HasCachedResults())
        {
            var cachedResults = RelationErrorsCache.GetCachedResults();
            if (cachedResults.HasValue)
            {
                var cacheTime = RelationErrorsCache.GetCacheTimestamp();
                Log.Information("Returning cached relation errors from {CacheTime}", cacheTime);
                return cachedResults.Value;
            }
        }

        // Fall back to immediate analysis
        Log.Information("No cached results available, performing immediate relation error analysis");
        return _relationErrors.GetErrors();
    }

    [AccessOnlyAsAdmin]
    [ValidateAntiForgeryToken]
    [HttpPost]
    public VueMaintenanceResult StartRelationAnalysis()
    {
        var jobTrackingId = JobTracking.CreateJob("RelationErrorAnalysis");

        JobScheduler.StartImmediately_RelationErrorAnalysis(jobTrackingId);

        return new VueMaintenanceResult
        {
            Success = true,
            Data = jobTrackingId
        };
    }

    [AccessOnlyAsAdmin]
    [ValidateAntiForgeryToken]
    [HttpPost]
    public VueMaintenanceResult ClearRelationErrorsCache()
    {
        RelationErrorsCache.ClearCache();
        Log.Information("Relation errors cache cleared");

        return new VueMaintenanceResult
        {
            Success = true,
            Data = "Relation errors cache has been cleared."
        };
    }

    [AccessOnlyAsAdmin]
    [ValidateAntiForgeryToken]
    [HttpPost]
    public VueMaintenanceResult HealRelations([FromForm] int pageId)
    {
        var result = _relationErrors.HealErrors(pageId);

        return new VueMaintenanceResult
        {
            Success = result.Success,
            Data = result.Message
        };
    }

    // Mmap Cache Methods
    [AccessOnlyAsAdmin]
    [ValidateAntiForgeryToken]
    [HttpPost]
    public VueMaintenanceResult RefreshMmapCaches()
    {
        var jobTrackingId = JobTracking.CreateJob("RefreshMmapCaches");

        JobScheduler.StartImmediately_MmapCacheRefresh(jobTrackingId);

        return new VueMaintenanceResult
        {
            Success = true,
            Data = jobTrackingId
        };
    }

    [AccessOnlyAsAdmin]
    [HttpPost]
    public MmapCacheStatusResponse GetMmapCacheStatus()
    {
        return _mmapCacheStatusService.GetCacheStatus();
    }

    // AI Model Management

    // Section 1: Whitelisted models - flat list per provider
    public readonly record struct WhitelistedModel(
        int Id,
        string Provider,
        string ModelId,
        string DisplayName,
        decimal TokenCostMultiplier,
        decimal InputPricePerMillion,
        decimal OutputPricePerMillion,
        bool HasUsage,
        bool IsEnabled);

    public readonly record struct GetWhitelistedModelsResponse(
        bool Success,
        List<WhitelistedModel> Models,
        string? ImagePromptModelId);

    // Section 2: All available models grouped by provider only
    public readonly record struct AvailableModel(
        string ModelId,
        string DisplayName,
        bool IsWhitelisted,
        bool IsArchived);

    public readonly record struct ProviderModels(
        string ProviderName,
        List<AvailableModel> Models);

    public readonly record struct GetAllProviderModelsResponse(
        bool Success,
        List<ProviderModels> Providers,
        string Error);



    /// <summary>
    /// Get all whitelisted models for display
    /// </summary>
    [AccessOnlyAsAdmin]
    [HttpGet]
    public GetWhitelistedModelsResponse GetWhitelistedAiModels()
    {
        var allWhitelisted = _aiModelWhitelistRepo.GetAllFromDb();

        var models = allWhitelisted
            .Select(model => new WhitelistedModel(
                model.Id,
                model.Provider.ToString(),
                model.ModelId,
                model.DisplayName,
                model.TokenCostMultiplier,
                model.InputPricePerMillion,
                model.OutputPricePerMillion,
                _aiUsageLogRepo.HasUsageForModel(model.ModelId),
                model.IsEnabled))
            .ToList();

        return new GetWhitelistedModelsResponse(true, models, AiModelCache.GetImagePromptModelId());
    }

    /// <summary>
    /// Fetch all models from all providers with whitelist status
    /// </summary>
    [AccessOnlyAsAdmin]
    [ValidateAntiForgeryToken]
    [HttpPost]
    public async Task<GetAllProviderModelsResponse> FetchAllProviderModels()
    {
        var allWhitelisted = _aiModelWhitelistRepo.GetAllFromDb();
        var whitelistedIds = allWhitelisted
            .Select(model => model.ModelId)
            .ToHashSet();
        var archivedIds = allWhitelisted
            .Where(model => !model.IsEnabled)
            .Select(model => model.ModelId)
            .ToHashSet();

        var providers = new List<ProviderModels>();

        // Fetch Anthropic models
        var anthropicModels = await _aiModelRegistry.FetchAnthropicModelsAsync();
        if (anthropicModels.Any())
        {
            var models = anthropicModels
                .Select(model => new AvailableModel(
                    model.ModelId,
                    model.DisplayName,
                    whitelistedIds.Contains(model.ModelId),
                    archivedIds.Contains(model.ModelId)))
                .ToList();

            providers.Add(new ProviderModels("Anthropic", models));
        }

        // Fetch OpenAI models
        var openAiModels = await _aiModelRegistry.FetchOpenAiModelsAsync();
        if (openAiModels.Any())
        {
            var models = openAiModels
                .Select(model => new AvailableModel(
                    model.ModelId,
                    model.DisplayName,
                    whitelistedIds.Contains(model.ModelId),
                    archivedIds.Contains(model.ModelId)))
                .ToList();

            providers.Add(new ProviderModels("OpenAI", models));
        }

        return new GetAllProviderModelsResponse(true, providers, null);
    }

    /// <summary>
    /// Add a model to the whitelist
    /// </summary>
    [AccessOnlyAsAdmin]
    [ValidateAntiForgeryToken]
    [HttpPost]
    public VueMaintenanceResult AddToWhitelist(
        [FromForm] string modelId,
        [FromForm] string modelProvider,
        [FromForm] string displayName)
    {
        if (!Enum.TryParse<AiTextModelProvider>(modelProvider, out var provider))
        {
            return new VueMaintenanceResult { Success = false, Data = "Invalid provider" };
        }

        var existing = _aiModelWhitelistRepo.GetByModelId(modelId);
        if (existing != null)
        {
            return new VueMaintenanceResult { Success = false, Data = "Model already whitelisted" };
        }

        var model = new AiModelWhitelist
        {
            ModelId = modelId,
            DisplayName = displayName ?? modelId,
            Provider = provider,
            TokenCostMultiplier = 1.0m,
            IsEnabled = true
        };

        _aiModelWhitelistRepo.SaveModel(model);
        return new VueMaintenanceResult { Success = true, Data = "Model added to whitelist" };
    }

    /// <summary>
    /// Remove a model from the whitelist by ID.
    /// Blocked if the model has usage records with prices set.
    /// </summary>
    [AccessOnlyAsAdmin]
    [ValidateAntiForgeryToken]
    [HttpPost]
    public VueMaintenanceResult RemoveFromWhitelistById([FromForm] int id)
    {
        var model = _aiModelWhitelistRepo.GetById(id);
        if (model == null)
        {
            return new VueMaintenanceResult { Success = false, Data = "Model not found" };
        }

        if (model.ModelId == AiModelCache.GetImagePromptModelId())
        {
            return new VueMaintenanceResult { Success = false, Data = "Model is currently used for image prompt generation. Change the selection first." };
        }

        var hasPrices = model.InputPricePerMillion > 0 || model.OutputPricePerMillion > 0;
        if (hasPrices && _aiUsageLogRepo.HasUsageForModel(model.ModelId))
        {
            return new VueMaintenanceResult { Success = false, Data = "Model has usage records with prices. Use archive instead of delete." };
        }

        _aiModelWhitelistRepo.DeleteModel(id);
        return new VueMaintenanceResult { Success = true, Data = "Model removed from whitelist" };
    }

    /// <summary>
    /// Archive a model (disable it) instead of deleting when it has usage records.
    /// </summary>
    [AccessOnlyAsAdmin]
    [ValidateAntiForgeryToken]
    [HttpPost]
    public VueMaintenanceResult ArchiveWhitelistModel([FromForm] int id)
    {
        var model = _aiModelWhitelistRepo.GetById(id);
        if (model == null)
        {
            return new VueMaintenanceResult { Success = false, Data = "Model not found" };
        }

        if (model.ModelId == AiModelCache.GetImagePromptModelId())
        {
            return new VueMaintenanceResult { Success = false, Data = "Model is currently used for image prompt generation. Change the selection first." };
        }

        model.IsEnabled = false;
        _aiModelWhitelistRepo.Update(model);
        _aiModelWhitelistRepo.Flush();
        AiModelCache.AddOrUpdate(model);
        return new VueMaintenanceResult { Success = true, Data = "Model archived" };
    }

    /// <summary>
    /// Unarchive a model (re-enable it).
    /// </summary>
    [AccessOnlyAsAdmin]
    [ValidateAntiForgeryToken]
    [HttpPost]
    public VueMaintenanceResult UnarchiveWhitelistModel([FromForm] int id)
    {
        var model = _aiModelWhitelistRepo.GetById(id);
        if (model == null)
        {
            return new VueMaintenanceResult { Success = false, Data = "Model not found" };
        }

        model.IsEnabled = true;
        _aiModelWhitelistRepo.Update(model);
        _aiModelWhitelistRepo.Flush();
        AiModelCache.AddOrUpdate(model);
        return new VueMaintenanceResult { Success = true, Data = "Model unarchived" };
    }

    [AccessOnlyAsAdmin]
    [ValidateAntiForgeryToken]
    [HttpPost]
    public VueMaintenanceResult SetImagePromptModel([FromForm] string? modelId)
    {
        if (!string.IsNullOrEmpty(modelId))
        {
            var model = _aiModelWhitelistRepo.GetByModelId(modelId);
            if (model == null || !model.IsEnabled)
            {
                return new VueMaintenanceResult { Success = false, Data = "Model not found or not enabled" };
            }
        }

        _dbSettingsRepo.SetImagePromptModelId(string.IsNullOrEmpty(modelId) ? null : modelId);
        return new VueMaintenanceResult { Success = true, Data = "Image prompt model updated" };
    }

    /// <summary>
    /// Update token cost multiplier for a whitelisted model
    /// </summary>
    [AccessOnlyAsAdmin]
    [ValidateAntiForgeryToken]
    [HttpPost]
    public VueMaintenanceResult UpdateWhitelistCostRate([FromForm] int id, [FromForm] decimal tokenCostMultiplier)
    {
        var model = _aiModelWhitelistRepo.GetById(id);
        if (model == null)
        {
            return new VueMaintenanceResult { Success = false, Data = "Model not found" };
        }

        model.TokenCostMultiplier = tokenCostMultiplier;
        _aiModelWhitelistRepo.Update(model);
        _aiModelWhitelistRepo.Flush();
        AiModelCache.AddOrUpdate(model);
        return new VueMaintenanceResult { Success = true, Data = "Cost rate updated" };
    }

    /// <summary>
    /// Update display name for a whitelisted model
    /// </summary>
    [AccessOnlyAsAdmin]
    [ValidateAntiForgeryToken]
    [HttpPost]
    public VueMaintenanceResult UpdateWhitelistDisplayName([FromForm] int id, [FromForm] string displayName)
    {
        var model = _aiModelWhitelistRepo.GetById(id);
        if (model == null)
        {
            return new VueMaintenanceResult { Success = false, Data = "Model not found" };
        }

        model.DisplayName = displayName;
        _aiModelWhitelistRepo.Update(model);
        _aiModelWhitelistRepo.Flush();
        AiModelCache.AddOrUpdate(model);
        return new VueMaintenanceResult { Success = true, Data = "Display name updated" };
    }

    /// <summary>
    /// Update dollar prices per million tokens (input and output) for a whitelisted model
    /// </summary>
    [AccessOnlyAsAdmin]
    [ValidateAntiForgeryToken]
    [HttpPost]
    public VueMaintenanceResult UpdateWhitelistPrices(
        [FromForm] int id,
        [FromForm] decimal inputPricePerMillion,
        [FromForm] decimal outputPricePerMillion)
    {
        var model = _aiModelWhitelistRepo.GetById(id);
        if (model == null)
        {
            return new VueMaintenanceResult { Success = false, Data = "Model not found" };
        }

        model.InputPricePerMillion = inputPricePerMillion;
        model.OutputPricePerMillion = outputPricePerMillion;
        _aiModelWhitelistRepo.Update(model);
        _aiModelWhitelistRepo.Flush();
        AiModelCache.AddOrUpdate(model);
        return new VueMaintenanceResult { Success = true, Data = "Prices updated" };
    }

    public readonly record struct AiCostsByDayAndModelResult(
        List<AiDailyCostByModelItem> Items,
        decimal TotalCostUsd);

    public readonly record struct AiDailyCostByModelItem(
        string Date,
        string ModelId,
        string DisplayName,
        long RequestCount,
        long TotalInputTokens,
        long TotalOutputTokens,
        decimal TotalInputCostUsd,
        decimal TotalOutputCostUsd,
        decimal TotalCostUsd);

    /// <summary>
    /// Get AI costs grouped by day and model
    /// </summary>
    [AccessOnlyAsAdmin]
    [ValidateAntiForgeryToken]
    [HttpPost]
    public AiCostsByDayAndModelResult GetAiCostsByDayAndModel([FromForm] int days = 30)
    {
        var fromDate = DateTime.UtcNow.AddDays(-days);
        var data = _aiUsageLogRepo.GetCostSummaryByDayAndModel(fromDate);

        var items = data.Select(d => new AiDailyCostByModelItem(
            d.Date.ToString("yyyy-MM-dd"),
            d.ModelId,
            d.DisplayName ?? d.ModelId,
            d.RequestCount,
            d.TotalInputTokens,
            d.TotalOutputTokens,
            d.TotalInputCostUsd,
            d.TotalOutputCostUsd,
            d.TotalCostUsd)).ToList();

        return new AiCostsByDayAndModelResult(items, items.Sum(i => i.TotalCostUsd));
    }
}