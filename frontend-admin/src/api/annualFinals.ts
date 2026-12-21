import { apiClient } from './apiClient'

export type AnnualFinalTeam = {
  teamId: string
  teamName: string
  logoUrl: string | null
}

export type AnnualFinalMatch = {
  id: string
  homeTeamId: string
  awayTeamId: string
  matchDate: string | null
  startTime: string | null
  fieldId: string | null
  fieldName: string | null
  homeGoals: number | null
  awayGoals: number | null
  homePenalties: number | null
  awayPenalties: number | null
  winnerTeamId: string | null
}

export type AnnualFinalDivision = {
  year: number
  divisionName: string
  divisionKey: string
  divisionId: string | null
  apertura: AnnualFinalTeam
  clausura: AnnualFinalTeam
  sameChampion: boolean
  match: AnnualFinalMatch | null
  winner: AnnualFinalTeam | null
}

export type AnnualFinalBoard = {
  hasAnnualFinal: boolean
  year: number | null
  years: number[]
  divisions: AnnualFinalDivision[]
}

export type SaveAnnualFinalPayload = {
  year: number
  divisionName: string
  homeTeamId?: string | null
  matchDate?: string | null
  startTime?: string | null
  fieldId?: string | null
  homeGoals?: number | null
  awayGoals?: number | null
  homePenalties?: number | null
  awayPenalties?: number | null
}

export const annualFinalsService = {
  getBoard: (leagueId: string, year?: number, signal?: AbortSignal) => {
    const query = year ? `?year=${year}` : ''
    return apiClient.get<AnnualFinalBoard>(`/api/leagues/${leagueId}/annual-finals${query}`, signal)
  },

  save: (leagueId: string, payload: SaveAnnualFinalPayload, signal?: AbortSignal) =>
    apiClient.put<AnnualFinalDivision>(`/api/leagues/${leagueId}/annual-finals`, payload, signal),
}
