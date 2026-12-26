import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import { FileUploadField, FormProblem } from '@moderato-dev/shell';
import { Card, FileList } from '@moderato-dev/ui-contracts/components';
import { useQuery } from '@tanstack/react-query';
import {
  getDownloadOwnAvatarThumbnailUrl,
  getDownloadOwnAvatarUrl,
  getStartIdentityAvatarUploadUrl,
  identityQueries,
  removeOwnAvatar,
  setOwnAvatar,
} from '../../api/generated/identity/index.js';
import { getOwnAccount } from '../../queries.js';

/** The picture of the user: an upload that is virus-checked first, shown once it is clean. */
export function AvatarSection() {
  const { t } = useTranslation('identity');
  const { data: account } = useQuery(getOwnAccount());
  const options = { invalidates: [identityQueries.all()] };
  const set = useApiMutation(
    ({ fileId }: { fileId: string }, init) => setOwnAvatar({ fileId }, init),
    options,
  );
  const remove = useApiMutation((_: Record<string, never>, init) => removeOwnAvatar(init), options);
  const version = `?v=${account?.avatar?.fileId ?? ''}`;
  const avatarUrl = `${getDownloadOwnAvatarUrl()}${version}`;
  // The thumbnail is made after the pick-up: until then (or for an older avatar) it is a 404, the row shows its placeholder.
  const thumbnailUrl = `${getDownloadOwnAvatarThumbnailUrl()}${version}`;
  return (
    <Card title={t('account.avatar')}>
      <FormProblem error={set.error ?? remove.error} testId="avatar-problem" />
      {account?.avatar ? (
        <FileList
          testId="avatar"
          label={t('account.avatar')}
          files={[
            {
              id: account.avatar.fileId,
              name: account.avatar.fileName ?? t('account.avatar'),
              size: account.avatar.size ?? 0,
              downloadUrl: avatarUrl,
              previewUrl: thumbnailUrl,
            },
          ]}
          onRemove={() => {
            remove.mutate({});
          }}
        />
      ) : null}
      <FileUploadField
        name="avatar"
        label={t('account.avatarUpload')}
        path={getStartIdentityAvatarUploadUrl()}
        types={['png', 'jpg', 'jpeg', 'webp']}
        value={null}
        onChange={(fileId) => {
          if (fileId) {
            set.mutate({ fileId });
          }
        }}
      />
    </Card>
  );
}
