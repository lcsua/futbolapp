import { Routes, Route, Navigate } from 'react-router-dom'
import { AuthProvider } from './contexts/AuthContext'
import { LeagueProvider } from './contexts/LeagueContext'
import { PermissionProvider } from './contexts/PermissionContext'
import { AppLayout } from './components/AppLayout'
import { ProtectedRoute } from './components/ProtectedRoute'
import { LeagueScopedRoute } from './components/LeagueScopedRoute'
import { PermissionRoute } from './components/PermissionRoute'
import { LeaguesListPage } from './pages/LeaguesListPage'
import { CreateLeaguePage } from './pages/CreateLeaguePage'
import { EditLeaguePage } from './pages/EditLeaguePage'
import { SeasonsListPage } from './pages/SeasonsListPage'
import { CreateSeasonPage } from './pages/CreateSeasonPage'
import { EditSeasonPage } from './pages/EditSeasonPage'
import { DivisionsListPage } from './pages/DivisionsListPage'
import { CreateDivisionPage } from './pages/CreateDivisionPage'
import { EditDivisionPage } from './pages/EditDivisionPage'
import { TeamsListPage } from './pages/TeamsListPage'
import { ClubsListPage } from './pages/ClubsListPage'
import { CreateTeamPage } from './pages/CreateTeamPage'
import { EditTeamPage } from './pages/EditTeamPage'
import { BulkTeamImportPage } from './pages/BulkTeamImportPage'
import { NeverAssignedTeamsPage } from './pages/NeverAssignedTeamsPage'
import { SeasonSetupPage } from './pages/SeasonSetupPage'
import { AdvancedSeasonSetupPage } from './pages/AdvancedSeasonSetupPage'
import { FieldsListPage } from './pages/FieldsListPage'
import { CreateFieldPage } from './pages/CreateFieldPage'
import { EditFieldPage } from './pages/EditFieldPage'
import { CompetitionRulesPage } from './pages/CompetitionRulesPage'
import { MatchRulesPage } from './pages/MatchRulesPage'
import { DivisionSchedulingRulesPage } from './pages/DivisionSchedulingRulesPage'
import { SeasonDivisionSchedulingHubPage } from './pages/SeasonDivisionSchedulingHubPage'
import { FixturesPage } from './pages/FixturesPage'
import { MatchesPage } from './pages/MatchesPage'
import { MatchDetailPage } from './pages/MatchDetailPage'
import { StandingsPage } from './pages/StandingsPage'
import { TeamPlayersPage } from './pages/TeamPlayersPage'
import { LoginPage } from './pages/LoginPage'
import { UsersPage } from './pages/UsersPage'
import { RolesPage } from './pages/RolesPage'
import { LeagueAdsPage } from './pages/LeagueAdsPage'
import { LeagueChampionsPage } from './pages/LeagueChampionsPage'
import { AnnualFinalsPage } from './pages/AnnualFinalsPage'

export default function App() {
  return (
    <AuthProvider>
      <Routes>
        <Route path="/login" element={<LoginPage />} />
        <Route
          path="/"
          element={
            <ProtectedRoute>
              <LeagueProvider>
                <PermissionProvider>
                  <AppLayout />
                </PermissionProvider>
              </LeagueProvider>
            </ProtectedRoute>
          }
        >
          <Route index element={<LeaguesListPage />} />
          <Route path="leagues/new" element={<CreateLeaguePage />} />
          <Route path="leagues/:leagueId/edit" element={<EditLeaguePage />} />
          <Route path="leagues/:leagueId/seasons" element={<SeasonsListPage />} />
          <Route path="leagues/:leagueId/seasons/new" element={<CreateSeasonPage />} />
          <Route path="leagues/:leagueId/seasons/:seasonId/edit" element={<EditSeasonPage />} />
          <Route
            path="leagues/:leagueId/seasons/:seasonId/division-scheduling"
            element={<SeasonDivisionSchedulingHubPage />}
          />
          <Route path="leagues/:leagueId/divisions" element={<DivisionsListPage />} />
          <Route path="leagues/:leagueId/divisions/new" element={<CreateDivisionPage />} />
          <Route path="leagues/:leagueId/divisions/:divisionId/edit" element={<EditDivisionPage />} />
          <Route path="leagues/:leagueId/teams" element={<TeamsListPage />} />
          <Route path="leagues/:leagueId/clubs" element={<ClubsListPage />} />
          <Route path="leagues/:leagueId/teams/new" element={<CreateTeamPage />} />
          <Route path="leagues/:leagueId/teams/bulk" element={<BulkTeamImportPage />} />
          <Route path="leagues/:leagueId/teams/never-assigned" element={<NeverAssignedTeamsPage />} />
          <Route path="leagues/:leagueId/teams/:teamId/edit" element={<EditTeamPage />} />
          <Route path="leagues/:leagueId/teams/:teamId/players" element={<TeamPlayersPage />} />
          <Route path="leagues/:leagueId/season-setup" element={<SeasonSetupPage />} />
          <Route path="leagues/:leagueId/season-setup/advanced" element={<AdvancedSeasonSetupPage />} />
          <Route path="leagues/:leagueId/fields" element={<FieldsListPage />} />
          <Route path="leagues/:leagueId/fields/new" element={<CreateFieldPage />} />
          <Route path="leagues/:leagueId/fields/:fieldId/edit" element={<EditFieldPage />} />
          <Route path="leagues/:leagueId/ads" element={<LeagueAdsPage />} />
          <Route path="leagues/:leagueId/champions" element={<LeagueChampionsPage />} />
          <Route path="leagues/:leagueId/annual-finals" element={<AnnualFinalsPage />} />
          <Route path="leagues/:leagueId/competition-rules" element={<CompetitionRulesPage />} />
          <Route path="leagues/:leagueId/match-rules" element={<MatchRulesPage />} />
          <Route
            path="leagues/:leagueId/seasons/:seasonId/divisions/:divisionId/division-scheduling-rules"
            element={<DivisionSchedulingRulesPage />}
          />
          <Route path="leagues/:leagueId/fixtures" element={<FixturesPage />} />
          <Route path="leagues/:leagueId/matches" element={<MatchesPage />} />
          <Route path="leagues/:leagueId/matches/:matchId" element={<MatchDetailPage />} />
          <Route path="leagues/:leagueId/standings" element={<StandingsPage />} />
          <Route element={<LeagueScopedRoute />}>
            <Route path="seasons" element={<SeasonsListPage />} />
            <Route path="seasons/new" element={<CreateSeasonPage />} />
            <Route path="seasons/:seasonId/edit" element={<EditSeasonPage />} />
            <Route path="seasons/:seasonId/division-scheduling" element={<SeasonDivisionSchedulingHubPage />} />
            <Route path="divisions" element={<DivisionsListPage />} />
            <Route path="divisions/new" element={<CreateDivisionPage />} />
            <Route path="divisions/:divisionId/edit" element={<EditDivisionPage />} />
            <Route path="teams" element={<TeamsListPage />} />
            <Route path="clubs" element={<ClubsListPage />} />
            <Route path="teams/new" element={<CreateTeamPage />} />
            <Route path="teams/bulk" element={<BulkTeamImportPage />} />
            <Route path="teams/never-assigned" element={<NeverAssignedTeamsPage />} />
            <Route path="teams/:teamId/edit" element={<EditTeamPage />} />
            <Route path="teams/:teamId/players" element={<TeamPlayersPage />} />
            <Route path="season-setup" element={<SeasonSetupPage />} />
            <Route path="season-setup/advanced" element={<AdvancedSeasonSetupPage />} />
            <Route path="fields" element={<FieldsListPage />} />
            <Route path="fields/new" element={<CreateFieldPage />} />
            <Route path="fields/:fieldId/edit" element={<EditFieldPage />} />
            <Route path="ads" element={<LeagueAdsPage />} />
            <Route path="champions" element={<LeagueChampionsPage />} />
            <Route path="annual-finals" element={<AnnualFinalsPage />} />
            <Route path="competition-rules" element={<CompetitionRulesPage />} />
            <Route path="match-rules" element={<MatchRulesPage />} />
            <Route
              path="seasons/:seasonId/divisions/:divisionId/division-scheduling-rules"
              element={<DivisionSchedulingRulesPage />}
            />
            <Route path="fixtures" element={<FixturesPage />} />
            <Route path="matches" element={<MatchesPage />} />
            <Route path="matches/:matchId" element={<MatchDetailPage />} />
            <Route path="standings" element={<StandingsPage />} />
            <Route element={<PermissionRoute permission="users" />}>
              <Route path="users" element={<UsersPage />} />
            </Route>
            <Route element={<PermissionRoute permission="roles" />}>
              <Route path="roles" element={<RolesPage />} />
            </Route>
          </Route>
        </Route>
        <Route path="*" element={<Navigate to="/" replace />} />
      </Routes>
    </AuthProvider>
  )
}
