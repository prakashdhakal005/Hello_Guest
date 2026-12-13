export interface UserRestaurant {
  id: string;
  name: string;
  slug: string;
  roleName: string;
}

export interface BranchOption {
  id: string;
  name: string;
  code: string;
  isDefault: boolean;
}

export interface AuthUser {
  id: string;
  email: string;
  fullName: string;
  isSuperAdmin: boolean;
  activeRestaurantId: string | null;
  activeRestaurantName: string | null;
  activeRestaurantLogoUrl: string | null;
  timezone: string | null;
  roleName: string | null;
  permissions: string[];
  assignedBranchIds: string[];
  restaurants: UserRestaurant[];
  branches: BranchOption[];
}

export interface AuthTokenResponse {
  accessToken: string;
  expiresAtUtc: string;
  user: AuthUser;
}

export interface PagedResult<T> {
  items: T[];
  totalCount: number;
  page: number;
  pageSize: number;
  totalPages: number;
}

export interface GuestSummary {
  id: string;
  guestCode: string;
  fullName: string;
  phoneE164: string;
  email: string | null;
  dateOfBirth: string | null;
  birthMonth: number | null;
  birthDay: number | null;
  dobYearKnown: boolean;
  whatsAppOptIn: boolean;
  marketingOptIn: boolean;
  status: string;
  totalVisits: number;
  lastVisitAtUtc: string | null;
  createdAtUtc: string;
}

export interface GuestVisitItem {
  id: string;
  branchId: string;
  branchName: string;
  visitSource: string;
  visitedAtUtc: string;
  notes: string | null;
}

export interface GuestRedemptionHistory {
  id: string;
  rewardId: string;
  rewardTitle: string;
  branchName: string;
  redemptionYear: number;
  billReference: string | null;
  billAmount: number | null;
  discountApplied: number;
  status: string;
  redeemedAtUtc: string;
}

export interface GuestDetail {
  guest: GuestSummary;
  activeQrPayload: string | null;
  preferences: string | null;
  notes: string | null;
  registeredBranchId: string | null;
  registeredBranchName: string | null;
  recentVisits: GuestVisitItem[];
  redemptions: GuestRedemptionHistory[];
}

export interface EligibleReward {
  rewardId: string;
  title: string;
  description: string | null;
  rewardType: number;
  discountValue: number;
  minBillAmount: number | null;
  isEligibleNow: boolean;
  eligibilityReason: string;
  windowStart: string | null;
  windowEnd: string | null;
}

export interface QrVerificationResult {
  guest: GuestSummary;
  eligibleRewards: EligibleReward[];
}

export interface BirthdayGuest {
  guestId: string;
  guestCode: string;
  fullName: string;
  phoneE164: string;
  birthMonth: number;
  birthDay: number;
  upcomingBirthdayDate: string;
  daysUntilBirthday: number;
  whatsAppOptIn: boolean;
  totalVisits: number;
  hasRedeemedThisYear: boolean;
}

export interface BirthdayCalendarResponse {
  restaurantLocalDate: string;
  timezone: string;
  birthdays: BirthdayGuest[];
}

export interface BirthdayReward {
  id: string;
  eligibleBranchId: string | null;
  eligibleBranchName: string | null;
  title: string;
  description: string | null;
  rewardType: number;
  discountValue: number;
  minBillAmount: number | null;
  validDaysBefore: number;
  validDaysAfter: number;
  maxRedemptionsPerCycle: number;
  isActive: boolean;
}

export interface VisitListItem {
  id: string;
  guestId: string;
  guestCode: string;
  guestName: string;
  phoneE164: string;
  branchId: string;
  branchName: string;
  visitSource: string;
  visitedAtUtc: string;
  notes: string | null;
}

export interface DashboardSummary {
  totalGuests: number;
  newGuestsInPeriod: number;
  totalVisitsInPeriod: number;
  repeatGuestsCount: number;
  repeatGuestRatePercent: number;
  todaysBirthdaysCount: number;
  upcomingBirthdays7DaysCount: number;
  redemptionsInPeriod: number;
  dailyVisits: { date: string; count: number }[];
  todaysBirthdays: BirthdayGuest[];
  recentVisits: VisitListItem[];
}

export interface RestaurantProfile {
  id: string;
  name: string;
  slug: string;
  logoUrl: string | null;
  email: string;
  phoneE164: string;
  addressLine: string | null;
  city: string | null;
  state: string | null;
  country: string;
  timezone: string;
  status: string;
  visitCooldownMinutes: number;
  birthdayGreetingHourLocal: number;
  requireDobOnRegistration: boolean;
}

export interface BranchItem {
  id: string;
  name: string;
  code: string;
  phoneE164: string | null;
  addressLine: string | null;
  city: string | null;
  isDefault: boolean;
  isActive: boolean;
}

export interface StaffMember {
  restaurantUserId: string;
  userId: string;
  fullName: string;
  email: string;
  phoneE164: string | null;
  roleName: string;
  assignedBranchIds: string[];
  isActive: boolean;
  createdAtUtc: string;
}

export interface PlatformRestaurant {
  id: string;
  name: string;
  slug: string;
  logoUrl: string | null;
  email: string;
  city: string;
  status: string;
  planName: string;
  guestCount: number;
  createdAtUtc: string;
}

export interface SystemLogItem {
  id: string;
  timestampUtc: string;
  level: string;
  message: string;
  exception: string | null;
  sourceContext: string | null;
  eventName: string | null;
  traceId: string | null;
  restaurantId: string | null;
  userId: string | null;
  requestPath: string | null;
  statusCode: number | null;
}

export interface GuestImportRowError {
  rowNumber: number;
  rawPhone: string;
  reason: string;
}

export interface GuestImportResult {
  totalRows: number;
  importedCount: number;
  skippedDuplicateCount: number;
  errorCount: number;
  errors: GuestImportRowError[];
}

export interface PilotKpiItem {
  key: string;
  label: string;
  actualValue: number | null;
  unit: string;
  targetValue: number;
  isTelemetryAvailable: boolean;
  numerator: number | null;
  denominator: number | null;
  definition: string;
  availabilityNote: string | null;
}

export interface StaffFeedbackItem {
  id: string;
  branchId: string | null;
  branchName: string | null;
  overallRating: number;
  easeOfUseRating: number | null;
  comment: string | null;
  submittedAtUtc: string;
}

export interface PilotKpiReport {
  windowDays: number;
  periodStartUtc: string;
  periodEndUtc: string;
  kpis: PilotKpiItem[];
  recentFeedback: StaffFeedbackItem[];
}
