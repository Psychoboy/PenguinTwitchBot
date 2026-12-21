import { MantineProvider } from '@mantine/core';
import { fireEvent, render, screen } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import { TwitchEventTriggerPanel, type TwitchEventConfigModel } from './TwitchEventTriggerPanel';

const EVENT = 'ChannelCustomPowerUpRedemptionAdd';
const events = [
  {
    name: EVENT,
    displayName: 'Custom Power-up Redemption',
    description: '',
    supportsFiltering: true,
    filterOptions: ['CustomPowerUpTitles', 'CustomPowerUpRewardIds'],
    availableVariables: [],
  },
];
const powerUps = [
  { id: 'p1', title: 'Confetti', bits: 300 },
  { id: 'p2', title: 'Rain', bits: 100 },
];

function renderPanel(config: Partial<TwitchEventConfigModel>, customPowerUps = powerUps) {
  const onChange = vi.fn();
  render(
    <MantineProvider>
      <TwitchEventTriggerPanel
        events={events}
        channelPointRewards={[]}
        customPowerUps={customPowerUps}
        config={{ EventName: EVENT, ...config }}
        onChange={onChange}
      />
    </MantineProvider>,
  );
  return onChange;
}

const pick = (name: string) => {
  fireEvent.click(screen.getAllByLabelText('Custom Power-ups').find((el) => el.tagName === 'INPUT')!);
  fireEvent.click(screen.getByRole('option', { name, hidden: true }));
};

describe('TwitchEventTriggerPanel custom Power-ups', () => {
  it('saves the ID of the chosen Power-up', () => {
    const onChange = renderPanel({});
    pick('Confetti (300 bits)');
    expect(onChange).toHaveBeenCalledWith({ EventName: EVENT, CustomPowerUpRewardIds: ['p1'], CustomPowerUpTitles: [] });
  });

  it('keeps a Power-up saved by name when another is added', () => {
    const onChange = renderPanel({ CustomPowerUpTitles: ['confetti'] });
    pick('Rain (100 bits)');
    expect(onChange).toHaveBeenCalledWith({ EventName: EVENT, CustomPowerUpRewardIds: ['p1', 'p2'], CustomPowerUpTitles: [] });
  });

  it('points out saved Power-ups that are not on Twitch', () => {
    renderPanel({ CustomPowerUpTitles: ['Gone'], CustomPowerUpRewardIds: ['old'] });
    expect(screen.getByText(/Not on Twitch: Gone/)).toBeInTheDocument();
    expect(screen.getAllByText('Not on Twitch (old)').length).toBeGreaterThan(0);
  });

  it('only selects Power-ups that match both the saved names and IDs', () => {
    const onChange = renderPanel({ CustomPowerUpTitles: ['Confetti', 'Rain'], CustomPowerUpRewardIds: ['p1'] }, [
      ...powerUps,
      { id: 'p3', title: 'Snow', bits: 50 },
    ]);
    pick('Snow (50 bits)');
    expect(onChange).toHaveBeenCalledWith({ EventName: EVENT, CustomPowerUpRewardIds: ['p1', 'p3'], CustomPowerUpTitles: [] });
  });

  it('allows typing names and IDs when Twitch returns no Power-ups', () => {
    renderPanel({}, []);
    for (const label of ['Custom Power-up Names', 'Custom Power-up IDs']) {
      expect(screen.getAllByLabelText(label).some((el) => el.tagName === 'INPUT')).toBe(true);
    }
  });
});
