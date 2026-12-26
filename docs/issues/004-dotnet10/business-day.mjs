// The day the API calls "today" (its setting Business:TimeZone), plus n days, as yyyy-MM-dd. Until #180 the scenario
// counted in UTC, and two runs on each side of 21:00 of Brasilia differed in every date.
const format = new Intl.DateTimeFormat('en-CA', { timeZone: 'America/Sao_Paulo', year: 'numeric', month: '2-digit', day: '2-digit' });

export const businessDay = (instant, n = 0) => {
  const day = new Date(format.format(instant) + 'T00:00:00Z');
  day.setUTCDate(day.getUTCDate() + n);
  return day.toISOString().slice(0, 10);
};
