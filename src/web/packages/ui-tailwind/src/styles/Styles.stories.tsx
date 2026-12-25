import { BoardScreen } from '../testing/styles/BoardScreen.js';
import { EditScreen } from '../testing/styles/EditScreen.js';
import { ListScreen } from '../testing/styles/ListScreen.js';
import { StyledFrame } from '../testing/styles/StyledFrame.js';
import type { Meta, StoryObj } from '@storybook/react-vite';
import type { ReactElement } from 'react';
import compact from './compact.css?inline';
import vivid from './vivid.css?inline';
import warm from './warm.css?inline';

// The same screens in every ready-made style: a look that breaks in one style shows here.
const meta = { title: 'Styles', parameters: { layout: 'fullscreen' } } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

const story = (css: string, screen: ReactElement): Story => ({
  render: () => <StyledFrame css={css}>{screen}</StyledFrame>,
});

export const CompactList: Story = story(compact, <ListScreen />);
export const CompactEdit: Story = story(compact, <EditScreen />);
export const CompactBoard: Story = story(compact, <BoardScreen />);
export const CompactDialog: Story = story(compact, <BoardScreen dialog />);
export const WarmList: Story = story(warm, <ListScreen />);
export const WarmEdit: Story = story(warm, <EditScreen />);
export const WarmBoard: Story = story(warm, <BoardScreen />);
export const WarmDialog: Story = story(warm, <BoardScreen dialog />);
export const VividList: Story = story(vivid, <ListScreen />);
export const VividEdit: Story = story(vivid, <EditScreen />);
export const VividBoard: Story = story(vivid, <BoardScreen />);
export const VividDialog: Story = story(vivid, <BoardScreen dialog />);
