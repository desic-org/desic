import { CopyButton } from '../CopyButton'

// the last row of the <dl> on the page of an item, below CreatedAndModified, e.g. for support or for someone who connects another system to the api
export function ItemId({ id }: { id: string }) {
  return (
    <>
      <dt>Id</dt>
      <dd>
        {id} <CopyButton label="id" value={id} />
      </dd>
    </>
  )
}
