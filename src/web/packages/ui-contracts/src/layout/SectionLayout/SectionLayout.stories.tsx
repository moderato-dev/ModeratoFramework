import type { SectionLayoutProps } from '../../index.js';
import { Card, SectionLayout, Text } from '../../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';

const meta = { title: 'Layout/SectionLayout' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

const items = [
  { id: 'orders', label: 'Orders', description: 'Seats per order', to: '/settings/orders' },
  { id: 'mail', label: 'E-mail', description: 'Sender and mail server', to: '/settings/mail' },
  { id: 'limits', label: 'Call limits', to: '/settings/limits' },
];

const mail = (
  <Card title="E-mail">
    <Text>Messages to customers are sent from this address.</Text>
  </Card>
);

const settings = ({ children = mail, ...props }: Partial<SectionLayoutProps> = {}) => (
  <SectionLayout label="Settings" items={items} currentId="mail" listTo="/settings" {...props}>
    {children}
  </SectionLayout>
);

const onPhone = (props?: Partial<SectionLayoutProps>) => (
  <div style={{ width: '20rem' }}>{settings(props)}</div>
);

const nothingOpen = { currentId: undefined, children: <Text>Choose a section.</Text> };

export const SectionOpen: Story = { render: () => settings() };
export const NothingOpen: Story = { render: () => settings(nothingOpen) };
export const PhoneList: Story = { render: () => onPhone(nothingOpen) };
export const PhoneSection: Story = { render: () => onPhone() };
export const LongNames: Story = {
  render: () =>
    settings({
      items: [
        {
          id: 'mail',
          label: 'Aansprakelijkheidsverzekeringsmaatschappijen',
          description: 'Reservations:Orders:MaxSeatsPerOrderForEveryOrganisation',
          to: '/settings/mail',
        },
      ],
    }),
};
