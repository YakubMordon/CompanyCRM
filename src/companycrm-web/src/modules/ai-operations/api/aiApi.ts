import { apiClient } from '@/shared/api/apiClient';
import {
  ApplyCapacityAssignmentRequestDto,
  GenerateStandupBriefingRequestDto,
  SprintRetrospectiveDto,
  SprintRetrospectiveRequestDto,
  StandupBriefingDto,
  WorkItemCapacityRecommendationDto,
  WorkItemDto,
} from '@/shared/types';

export const aiApi = {
  getStandupBriefings: async (params?: { date?: string; projectId?: string }): Promise<StandupBriefingDto[]> => {
    const response = await apiClient.get<StandupBriefingDto[]>('/ai/standup-briefings', { params });
    return response.data;
  },

  generateStandupBriefing: async (request: GenerateStandupBriefingRequestDto): Promise<StandupBriefingDto> => {
    const response = await apiClient.post<StandupBriefingDto>('/ai/standup-briefings/generate', request);
    return response.data;
  },

  analyzeSprintRetrospective: async (request: SprintRetrospectiveRequestDto): Promise<SprintRetrospectiveDto> => {
    const response = await apiClient.post<SprintRetrospectiveDto>('/ai/retrospective', request);
    return response.data;
  },

  getCapacityRecommendations: async (params?: {
    projectId?: string;
    workItemId?: string;
    maxCandidates?: number;
  }): Promise<WorkItemCapacityRecommendationDto[]> => {
    const response = await apiClient.get<WorkItemCapacityRecommendationDto[]>('/ai/capacity-balancer/recommendations', {
      params,
    });
    return response.data;
  },

  assignRecommendedDeveloper: async (request: ApplyCapacityAssignmentRequestDto): Promise<WorkItemDto> => {
    const response = await apiClient.post<WorkItemDto>('/ai/capacity-balancer/assign', request);
    return response.data;
  },
};
