import { useEffect, useMemo, useRef, useState } from 'react'
import {
  Alert,
  Box,
  Button,
  CircularProgress,
  FormControl,
  InputLabel,
  MenuItem,
  Select,
  Stack,
  TextField,
  Typography,
} from '@mui/material'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useTranslation } from 'react-i18next'
import { annualFinalsService, type AnnualFinalDivision } from '../api/annualFinals'
import { fieldsService } from '../api/fields'
import { useActiveLeague, useLeagueId } from '../contexts/LeagueContext'

type Draft = {
  homeTeamId: string
  matchDate: string
  startTime: string
  fieldId: string
  homeGoals: string
  awayGoals: string
  homePenalties: string
  awayPenalties: string
}

function draftFrom(division: AnnualFinalDivision): Draft {
  return {
    homeTeamId: division.match?.homeTeamId ?? division.apertura.teamId,
    matchDate: division.match?.matchDate ?? '',
    startTime: division.match?.startTime ?? '',
    fieldId: division.match?.fieldId ?? '',
    homeGoals: division.match?.homeGoals?.toString() ?? '',
    awayGoals: division.match?.awayGoals?.toString() ?? '',
    homePenalties: division.match?.homePenalties?.toString() ?? '',
    awayPenalties: division.match?.awayPenalties?.toString() ?? '',
  }
}

function normalizeTimeForApi(value: string): string | null {
  const time = value.trim()
  if (!time) return null
  return time.length === 5 ? `${time}:00` : time
}

export function AnnualFinalsPage() {
  const { t } = useTranslation()
  const leagueId = useLeagueId()
  const activeLeague = useActiveLeague()
  const queryClient = useQueryClient()
  const [year, setYear] = useState<number | ''>('')
  const [drafts, setDrafts] = useState<Record<string, Draft>>({})
  const [message, setMessage] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)

  const boardQuery = useQuery({
    queryKey: ['annual-finals', leagueId, year],
    queryFn: ({ signal }) => annualFinalsService.getBoard(leagueId!, year === '' ? undefined : year, signal),
    enabled: !!leagueId,
  })

  const fieldsQuery = useQuery({
    queryKey: ['fields', leagueId],
    queryFn: ({ signal }) => fieldsService.getByLeagueId(leagueId!, signal),
    enabled: !!leagueId,
  })

  const loadedYear = useRef<number | ''>('')

  useEffect(() => {
    if (!boardQuery.data) return
    if (year === '' && boardQuery.data.year) setYear(boardQuery.data.year)
    setDrafts((current) => {
      const yearChanged = loadedYear.current !== year
      loadedYear.current = year
      const next = yearChanged ? {} : { ...current }
      for (const division of boardQuery.data.divisions) {
        if (!next[division.divisionKey]) next[division.divisionKey] = draftFrom(division)
      }
      return next
    })
  }, [boardQuery.data, year])

  const saveMutation = useMutation({
    mutationFn: (division: AnnualFinalDivision) => {
      const draft = drafts[division.divisionKey] ?? draftFrom(division)
      const homeGoals = draft.homeGoals.trim() === '' ? null : Number(draft.homeGoals)
      const awayGoals = draft.awayGoals.trim() === '' ? null : Number(draft.awayGoals)
      const tied = homeGoals != null && awayGoals != null && homeGoals === awayGoals
      return annualFinalsService.save(leagueId!, {
        year: division.year,
        divisionName: division.divisionName,
        homeTeamId: division.sameChampion ? division.apertura.teamId : draft.homeTeamId,
        matchDate: draft.matchDate || null,
        startTime: normalizeTimeForApi(draft.startTime),
        fieldId: draft.fieldId || null,
        homeGoals,
        awayGoals,
        homePenalties: tied && draft.homePenalties.trim() !== '' ? Number(draft.homePenalties) : null,
        awayPenalties: tied && draft.awayPenalties.trim() !== '' ? Number(draft.awayPenalties) : null,
      })
    },
    onSuccess: () => {
      setError(null)
      setMessage(t('annualFinals.saved'))
      void queryClient.invalidateQueries({ queryKey: ['annual-finals', leagueId] })
      void queryClient.invalidateQueries({ queryKey: ['leagues', leagueId, 'champions'] })
    },
    onError: (err) => {
      setMessage(null)
      setError(err instanceof Error ? err.message : t('annualFinals.saveFailed'))
    },
  })

  const fields = fieldsQuery.data ?? []
  const board = boardQuery.data
  const years = board?.years ?? []

  const title = useMemo(
    () => t('annualFinals.title', { league: activeLeague?.name ?? t('nav.leagues') }),
    [activeLeague?.name, t],
  )

  if (!leagueId) return <Alert severity="warning">{t('annualFinals.noLeague')}</Alert>

  return (
    <Box>
      <Typography variant="h5" component="h1" sx={{ fontWeight: 600, mb: 1 }}>
        {title}
      </Typography>
      <Typography color="text.secondary" sx={{ mb: 2 }}>
        {t('annualFinals.intro')}
      </Typography>

      {boardQuery.isLoading && <CircularProgress />}
      {boardQuery.isError && (
        <Alert severity="error">
          {boardQuery.error instanceof Error ? boardQuery.error.message : t('annualFinals.loadError')}
        </Alert>
      )}

      {board && !board.hasAnnualFinal && (
        <Alert severity="info">{t('annualFinals.disabled')}</Alert>
      )}

      {board?.hasAnnualFinal && (
        <>
          <FormControl size="small" sx={{ minWidth: 140, mb: 2 }}>
            <InputLabel id="annual-year">{t('annualFinals.year')}</InputLabel>
            <Select
              labelId="annual-year"
              label={t('annualFinals.year')}
              value={year}
              onChange={(e) => setYear(Number(e.target.value))}
            >
              {years.map((item) => (
                <MenuItem key={item} value={item}>{item}</MenuItem>
              ))}
            </Select>
          </FormControl>

          {board.divisions.length === 0 && (
            <Alert severity="info">{t('annualFinals.empty')}</Alert>
          )}

          <Stack spacing={2}>
            {board.divisions.map((division) => {
              const draft = drafts[division.divisionKey] ?? draftFrom(division)
              const setDraft = (patch: Partial<Draft>) =>
                setDrafts((current) => ({ ...current, [division.divisionKey]: { ...draft, ...patch } }))
              return (
                <Box key={division.divisionKey} sx={{ p: 2, border: '1px solid', borderColor: 'divider', borderRadius: 2 }}>
                  <Typography variant="h6" sx={{ mb: 0.5 }}>{division.divisionName}</Typography>
                  <Typography color="text.secondary" sx={{ mb: 1.5 }}>
                    {t('annualFinals.apertura')}: {division.apertura.teamName} · {t('annualFinals.clausura')}: {division.clausura.teamName}
                  </Typography>

                  {division.sameChampion ? (
                    <Alert severity="success" sx={{ mb: 1.5 }}>
                      {t('annualFinals.sameChampion', { team: division.apertura.teamName })}
                    </Alert>
                  ) : (
                    <Box sx={{ display: 'grid', gap: 1.5, gridTemplateColumns: { xs: '1fr', md: 'repeat(3, 1fr)' }, mb: 1.5 }}>
                      <FormControl size="small">
                        <InputLabel id={`home-${division.divisionKey}`}>{t('annualFinals.home')}</InputLabel>
                        <Select
                          labelId={`home-${division.divisionKey}`}
                          label={t('annualFinals.home')}
                          value={draft.homeTeamId}
                          onChange={(e) => setDraft({ homeTeamId: e.target.value })}
                        >
                          <MenuItem value={division.apertura.teamId}>{division.apertura.teamName}</MenuItem>
                          <MenuItem value={division.clausura.teamId}>{division.clausura.teamName}</MenuItem>
                        </Select>
                      </FormControl>
                      <TextField
                        size="small"
                        type="date"
                        label={t('annualFinals.date')}
                        InputLabelProps={{ shrink: true }}
                        value={draft.matchDate}
                        onChange={(e) => setDraft({ matchDate: e.target.value })}
                      />
                      <TextField
                        size="small"
                        type="time"
                        label={t('annualFinals.time')}
                        InputLabelProps={{ shrink: true }}
                        value={draft.startTime}
                        onChange={(e) => setDraft({ startTime: e.target.value })}
                      />
                      <FormControl size="small">
                        <InputLabel id={`field-${division.divisionKey}`}>{t('annualFinals.field')}</InputLabel>
                        <Select
                          labelId={`field-${division.divisionKey}`}
                          label={t('annualFinals.field')}
                          value={draft.fieldId}
                          onChange={(e) => setDraft({ fieldId: e.target.value })}
                        >
                          <MenuItem value="">{t('annualFinals.noField')}</MenuItem>
                          {fields.map((field) => (
                            <MenuItem key={field.id} value={field.id}>{field.name}</MenuItem>
                          ))}
                        </Select>
                      </FormControl>
                      <TextField
                        size="small"
                        type="number"
                        label={t('annualFinals.homeGoals')}
                        value={draft.homeGoals}
                        onChange={(e) => setDraft({ homeGoals: e.target.value })}
                        inputProps={{ min: 0 }}
                      />
                      <TextField
                        size="small"
                        type="number"
                        label={t('annualFinals.awayGoals')}
                        value={draft.awayGoals}
                        onChange={(e) => setDraft({ awayGoals: e.target.value })}
                        inputProps={{ min: 0 }}
                      />
                      {draft.homeGoals.trim() !== '' && draft.homeGoals === draft.awayGoals && (
                        <>
                          <TextField
                            size="small"
                            type="number"
                            label={t('annualFinals.homePenalties')}
                            value={draft.homePenalties}
                            onChange={(e) => setDraft({ homePenalties: e.target.value })}
                            inputProps={{ min: 0 }}
                          />
                          <TextField
                            size="small"
                            type="number"
                            label={t('annualFinals.awayPenalties')}
                            value={draft.awayPenalties}
                            onChange={(e) => setDraft({ awayPenalties: e.target.value })}
                            inputProps={{ min: 0 }}
                          />
                        </>
                      )}
                    </Box>
                  )}

                  {division.winner && (
                    <Typography sx={{ mb: 1.5, fontWeight: 600 }}>
                      {t('annualFinals.winner', { team: division.winner.teamName })}
                    </Typography>
                  )}

                  <Button
                    variant="contained"
                    disabled={saveMutation.isPending}
                    onClick={() => saveMutation.mutate(division)}
                  >
                    {division.sameChampion ? t('annualFinals.publish') : t('common.save')}
                  </Button>
                </Box>
              )
            })}
          </Stack>
        </>
      )}

      {message && <Alert severity="success" sx={{ mt: 2 }}>{message}</Alert>}
      {error && <Alert severity="error" sx={{ mt: 2 }}>{error}</Alert>}
    </Box>
  )
}
